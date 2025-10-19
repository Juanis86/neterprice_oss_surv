using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Newtonsoft.Json;
using Sentinel.UI.Utils;

namespace Sentinel.UI.Services
{
    /// <summary>
    /// Cliente WebSocket robusto para conexión con NATS via gateway.
    ///
    /// Features:
    /// - Reconexión automática con exponential backoff (1s → 30s)
    /// - Backpressure: límite de queue para evitar OOM
    /// - Thread-safe: callbacks ejecutados en MainThreadDispatcher
    /// - Suscripciones tipadas con Protobuf
    /// - Métricas integradas (msgs recibidos, errores, latencia)
    ///
    /// Arquitectura:
    ///   Unity ← MainThreadDispatcher ← NatsWsClient ← WebSocket ← Gateway (Go) ← NATS
    ///
    /// Uso:
    ///   var client = new NatsWsClient("ws://localhost:8765/ws");
    ///   await client.ConnectAsync();
    ///   await client.Subscribe<Detection>("events.detection.*.*", (det) => {
    ///       Debug.Log($"Detection: {det.Cls} @ {det.Conf}");
    ///   });
    /// </summary>
    public class NatsWsClient : IDisposable
    {
        // Configuración
        private readonly string _wsUrl;
        private readonly float _reconnectBaseSec;
        private readonly float _reconnectMaxSec;
        private readonly int _maxQueueSize;

        // Estado de conexión
        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private Task _recvLoop;
        private bool _isConnecting;
        private float _currentBackoffSec;

        // Suscripciones: subject → lista de handlers
        private readonly ConcurrentDictionary<string, List<Action<string>>> _subscriptions;

        // Métricas
        private long _msgsReceived;
        private long _msgsDropped;
        private long _reconnectAttempts;
        private DateTime _lastMessageTime;

        // Queue para backpressure
        private readonly ConcurrentQueue<string> _messageQueue;

        public NatsWsClient(
            string wsUrl,
            float reconnectBaseSec = 1.0f,
            float reconnectMaxSec = 30.0f,
            int maxQueueSize = 1000)
        {
            _wsUrl = wsUrl;
            _reconnectBaseSec = reconnectBaseSec;
            _reconnectMaxSec = reconnectMaxSec;
            _maxQueueSize = maxQueueSize;
            _currentBackoffSec = reconnectBaseSec;

            _subscriptions = new ConcurrentDictionary<string, List<Action<string>>>();
            _messageQueue = new ConcurrentQueue<string>();

            Debug.Log($"🔌 NatsWsClient creado: {_wsUrl}");
        }

        /// <summary>
        /// Conecta al WebSocket gateway con retry automático.
        /// </summary>
        public async Task ConnectAsync()
        {
            if (_isConnecting)
            {
                Debug.LogWarning("⚠️ NatsWsClient: Ya conectando, ignorando...");
                return;
            }

            _isConnecting = true;
            _cts = new CancellationTokenSource();

            await ConnectWithRetry();

            _isConnecting = false;
        }

        /// <summary>
        /// Reconexión con exponential backoff.
        /// </summary>
        private async Task ConnectWithRetry()
        {
            while (!_cts.Token.IsCancellationRequested)
            {
                try
                {
                    _ws = new ClientWebSocket();
                    await _ws.ConnectAsync(new Uri(_wsUrl), _cts.Token);

                    Debug.Log($"✅ NatsWsClient conectado: {_wsUrl}");

                    // Resetear backoff al conectar exitosamente
                    _currentBackoffSec = _reconnectBaseSec;
                    _reconnectAttempts = 0;

                    // Iniciar loop de recepción
                    _recvLoop = Task.Run(ReceiveLoop, _cts.Token);

                    return; // Conectado exitosamente
                }
                catch (Exception ex)
                {
                    _reconnectAttempts++;
                    Debug.LogWarning($"⚠️ NatsWsClient: Error conectando (intento {_reconnectAttempts}): {ex.Message}");

                    // Exponential backoff
                    await Task.Delay(TimeSpan.FromSeconds(_currentBackoffSec), _cts.Token);
                    _currentBackoffSec = Mathf.Min(_currentBackoffSec * 2f, _reconnectMaxSec);

                    Debug.Log($"🔄 NatsWsClient: Reintentando en {_currentBackoffSec}s...");
                }
            }
        }

        /// <summary>
        /// Loop de recepción de mensajes WebSocket.
        /// </summary>
        private async Task ReceiveLoop()
        {
            var buffer = new byte[8192]; // 8KB buffer

            try
            {
                while (_ws.State == WebSocketState.Open && !_cts.Token.IsCancellationRequested)
                {
                    var result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), _cts.Token);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        Debug.LogWarning("⚠️ NatsWsClient: Servidor cerró conexión");
                        await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Server closed", _cts.Token);
                        break;
                    }

                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        string message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        _lastMessageTime = DateTime.UtcNow;
                        _msgsReceived++;

                        // Backpressure: limitar queue
                        if (_messageQueue.Count >= _maxQueueSize)
                        {
                            _msgsDropped++;
                            if (_msgsDropped % 100 == 0)
                            {
                                Debug.LogWarning($"⚠️ NatsWsClient: Backpressure activo, {_msgsDropped} msgs dropeados");
                            }
                            continue;
                        }

                        _messageQueue.Enqueue(message);

                        // Procesar en MainThread
                        MainThreadDispatcher.Enqueue(() => ProcessMessage(message));
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_cts.Token.IsCancellationRequested)
                {
                    Debug.LogError($"❌ NatsWsClient: Error en ReceiveLoop: {ex.Message}");

                    // Reconectar automáticamente
                    MainThreadDispatcher.Enqueue(() => _ = ConnectWithRetry());
                }
            }
        }

        /// <summary>
        /// Procesa mensaje recibido y dispara callbacks correspondientes.
        /// Ejecutado en MainThread vía MainThreadDispatcher.
        /// </summary>
        private void ProcessMessage(string json)
        {
            try
            {
                // Parsear envelope del gateway
                var envelope = JsonConvert.DeserializeObject<NatsMessageEnvelope>(json);

                if (envelope == null || string.IsNullOrEmpty(envelope.Subject))
                {
                    Debug.LogWarning($"⚠️ NatsWsClient: Mensaje inválido sin subject");
                    return;
                }

                // Buscar suscripciones que matcheen el subject
                foreach (var kvp in _subscriptions)
                {
                    string pattern = kvp.Key;
                    if (MatchSubject(pattern, envelope.Subject))
                    {
                        foreach (var handler in kvp.Value)
                        {
                            try
                            {
                                handler?.Invoke(envelope.Data);
                            }
                            catch (Exception ex)
                            {
                                Debug.LogError($"❌ NatsWsClient: Error en handler para {envelope.Subject}: {ex.Message}");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"❌ NatsWsClient: Error procesando mensaje: {ex.Message}");
            }
            finally
            {
                // Remover del queue
                _messageQueue.TryDequeue(out _);
            }
        }

        /// <summary>
        /// Suscribe a un subject con wildcards NATS (* y >).
        /// Ejemplo: "events.detection.*.cam_01" o "events.alert.>"
        /// </summary>
        public Task Subscribe<T>(string subjectPattern, Action<T> handler) where T : class, new()
        {
            if (string.IsNullOrEmpty(subjectPattern))
            {
                throw new ArgumentException("Subject pattern no puede ser vacío");
            }

            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            // Wrapper para deserializar Protobuf
            Action<string> wrapper = (dataJson) =>
            {
                try
                {
                    // Deserializar JSON a Protobuf
                    var obj = JsonConvert.DeserializeObject<T>(dataJson);
                    handler(obj);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"❌ NatsWsClient: Error deserializando {typeof(T).Name}: {ex.Message}");
                }
            };

            // Agregar a suscripciones
            _subscriptions.AddOrUpdate(
                subjectPattern,
                new List<Action<string>> { wrapper },
                (key, list) =>
                {
                    list.Add(wrapper);
                    return list;
                });

            Debug.Log($"📡 NatsWsClient: Suscrito a {subjectPattern} → {typeof(T).Name}");

            return Task.CompletedTask;
        }

        /// <summary>
        /// Matchea subject contra pattern con wildcards NATS.
        /// * = matchea un token
        /// > = matchea todos los tokens restantes
        /// </summary>
        private bool MatchSubject(string pattern, string subject)
        {
            if (pattern == subject) return true;

            var patternTokens = pattern.Split('.');
            var subjectTokens = subject.Split('.');

            for (int i = 0; i < patternTokens.Length; i++)
            {
                if (patternTokens[i] == ">")
                {
                    return true; // > matchea todo lo que sigue
                }

                if (i >= subjectTokens.Length)
                {
                    return false; // Pattern más largo que subject
                }

                if (patternTokens[i] != "*" && patternTokens[i] != subjectTokens[i])
                {
                    return false; // No matchea
                }
            }

            return patternTokens.Length == subjectTokens.Length;
        }

        /// <summary>
        /// Desconecta del WebSocket.
        /// </summary>
        public async Task DisconnectAsync()
        {
            Debug.Log("🔌 NatsWsClient: Desconectando...");

            _cts?.Cancel();

            if (_ws != null && _ws.State == WebSocketState.Open)
            {
                await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Client disconnect", CancellationToken.None);
            }

            _ws?.Dispose();
            _recvLoop?.Wait(1000); // Wait max 1s
        }

        public void Dispose()
        {
            _ = DisconnectAsync();
            _cts?.Dispose();
        }

        // Propiedades públicas para métricas
        public long MessagesReceived => _msgsReceived;
        public long MessagesDropped => _msgsDropped;
        public long ReconnectAttempts => _reconnectAttempts;
        public int QueueSize => _messageQueue.Count;
        public bool IsConnected => _ws?.State == WebSocketState.Open;
        public DateTime LastMessageTime => _lastMessageTime;
    }

    /// <summary>
    /// Envelope del mensaje enviado por el gateway Go.
    /// </summary>
    internal class NatsMessageEnvelope
    {
        [JsonProperty("subject")]
        public string Subject { get; set; }

        [JsonProperty("data")]
        public string Data { get; set; }

        [JsonProperty("timestamp")]
        public long Timestamp { get; set; }
    }
}
