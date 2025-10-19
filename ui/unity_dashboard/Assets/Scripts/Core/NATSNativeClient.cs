using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Sentinel.UI.Models;

namespace Sentinel.UI.Core
{
    /// <summary>
    /// Cliente NATS nativo para recibir eventos de detección en tiempo real.
    /// Conexión directa a NATS (sin WebSocket) para mejor rendimiento.
    ///
    /// Uso:
    ///   var client = new NATSNativeClient("localhost", 4222);
    ///   await client.ConnectAsync();
    ///   client.Subscribe("detections.*", OnDetection);
    ///   client.Subscribe("alerts.*", OnAlert);
    /// </summary>
    public class NATSNativeClient : IDisposable
    {
        private readonly string _host;
        private readonly int _port;
        private TcpClient _tcpClient;
        private NetworkStream _stream;
        private CancellationTokenSource _cts;
        private bool _isConnected;
        private Dictionary<string, Action<string, string>> _subscriptions;
        private int _nextSid = 1;

        public bool IsConnected => _isConnected;

        public NATSNativeClient(string host = "localhost", int port = 4222)
        {
            _host = host;
            _port = port;
            _subscriptions = new Dictionary<string, Action<string, string>>();
        }

        /// <summary>
        /// Conecta al servidor NATS.
        /// </summary>
        public async Task<bool> ConnectAsync()
        {
            try
            {
                Debug.Log($"🔌 Conectando a NATS en {_host}:{_port}...");

                _tcpClient = new TcpClient();
                await _tcpClient.ConnectAsync(_host, _port);
                _stream = _tcpClient.GetStream();

                // Leer INFO del servidor
                byte[] buffer = new byte[4096];
                int bytesRead = await _stream.ReadAsync(buffer, 0, buffer.Length);
                string info = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                Debug.Log($"📡 NATS INFO: {info.Substring(0, Math.Min(100, info.Length))}...");

                // Enviar CONNECT
                string connectMsg = "CONNECT {\"verbose\":false,\"pedantic\":false,\"name\":\"unity-dashboard\"}\r\n";
                byte[] connectBytes = Encoding.UTF8.GetBytes(connectMsg);
                await _stream.WriteAsync(connectBytes, 0, connectBytes.Length);

                // Enviar PING para confirmar conexión
                byte[] pingBytes = Encoding.UTF8.GetBytes("PING\r\n");
                await _stream.WriteAsync(pingBytes, 0, pingBytes.Length);

                _isConnected = true;
                _cts = new CancellationTokenSource();

                // Iniciar lectura de mensajes en background
                _ = Task.Run(() => ReadMessagesLoop(_cts.Token));

                Debug.Log("✅ Conectado a NATS exitosamente");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"❌ Error conectando a NATS: {ex.Message}");
                _isConnected = false;
                return false;
            }
        }

        /// <summary>
        /// Suscribe a un subject de NATS.
        /// </summary>
        public void Subscribe(string subject, Action<string, string> onMessage)
        {
            if (!_isConnected)
            {
                Debug.LogWarning($"⚠️ No conectado a NATS, no se puede suscribir a {subject}");
                return;
            }

            int sid = _nextSid++;
            string sidStr = sid.ToString();
            _subscriptions[sidStr] = onMessage;

            // Enviar SUB subject sid
            string subMsg = $"SUB {subject} {sidStr}\r\n";
            byte[] subBytes = Encoding.UTF8.GetBytes(subMsg);
            _stream.Write(subBytes, 0, subBytes.Length);

            Debug.Log($"📬 Suscrito a: {subject} (SID: {sidStr})");
        }

        /// <summary>
        /// Loop de lectura de mensajes NATS.
        /// </summary>
        private async Task ReadMessagesLoop(CancellationToken ct)
        {
            byte[] buffer = new byte[65536]; // 64KB buffer
            StringBuilder messageBuilder = new StringBuilder();

            try
            {
                while (!ct.IsCancellationRequested && _isConnected)
                {
                    int bytesRead = await _stream.ReadAsync(buffer, 0, buffer.Length, ct);
                    if (bytesRead == 0) break;

                    string chunk = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    messageBuilder.Append(chunk);

                    // Procesar mensajes completos (terminan en \r\n)
                    string accumulated = messageBuilder.ToString();
                    string[] lines = accumulated.Split(new[] { "\r\n" }, StringSplitOptions.None);

                    for (int i = 0; i < lines.Length - 1; i++)
                    {
                        ProcessNatsMessage(lines[i]);
                    }

                    // Mantener la última línea incompleta
                    messageBuilder.Clear();
                    messageBuilder.Append(lines[lines.Length - 1]);
                }
            }
            catch (OperationCanceledException)
            {
                Debug.Log("🛑 Lectura NATS cancelada");
            }
            catch (Exception ex)
            {
                Debug.LogError($"❌ Error leyendo NATS: {ex.Message}");
                _isConnected = false;
            }
        }

        /// <summary>
        /// Procesa un mensaje NATS (MSG, PING, PONG, +OK, -ERR).
        /// </summary>
        private void ProcessNatsMessage(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;

            // PING -> responder PONG
            if (line.StartsWith("PING"))
            {
                byte[] pong = Encoding.UTF8.GetBytes("PONG\r\n");
                _stream.Write(pong, 0, pong.Length);
                return;
            }

            // MSG subject sid [reply-to] bytes
            if (line.StartsWith("MSG"))
            {
                string[] parts = line.Split(' ');
                if (parts.Length < 4) return;

                string subject = parts[1];
                string sid = parts[2];
                int payloadSize = int.Parse(parts[parts.Length - 1]);

                // Leer payload (siguiente línea)
                // NOTA: Simplificado - asume que el payload ya está en buffer
                // En producción, usar estado para leer payload completo
                return;
            }

            // +OK, -ERR, INFO, etc.
            if (line.StartsWith("+OK"))
            {
                // Confirmación
            }
            else if (line.StartsWith("-ERR"))
            {
                Debug.LogError($"❌ NATS Error: {line}");
            }
        }

        public void Dispose()
        {
            _isConnected = false;
            _cts?.Cancel();
            _stream?.Close();
            _tcpClient?.Close();
            Debug.Log("🔌 Desconectado de NATS");
        }
    }
}
