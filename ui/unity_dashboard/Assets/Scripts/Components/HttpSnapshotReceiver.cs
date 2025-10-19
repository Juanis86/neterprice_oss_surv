using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Sentinel.UI.Components
{
    /// <summary>
    /// Recibe frames JPEG del Video Compositor Service vía HTTP polling.
    ///
    /// Features:
    /// - Polling continuo con rate configurable (default 10 FPS)
    /// - Decodificación JPEG → Texture2D
    /// - Retry automático en caso de error
    /// - Events para first frame y errores
    ///
    /// Uso:
    ///   receiver.compositorUrl = "http://localhost:8081/frame/cam_01";
    ///   receiver.StartPolling();
    /// </summary>
    public class HttpSnapshotReceiver : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("URL del compositor (ej: http://localhost:8081/frame/cam_01)")]
        public string compositorUrl = "";

        [Tooltip("FPS de polling (frames por segundo)")]
        [Range(1, 30)]
        public int pollingFps = 10;

        [Tooltip("Timeout en segundos para cada request")]
        public float requestTimeout = 5f;

        [Tooltip("Target RawImage para mostrar el frame")]
        public RawImage targetImage;

        // Events
        public event Action FirstFrameReceived;
        public event Action<string> ConnectionError;

        // Estado
        private Texture2D _currentTexture;
        private Coroutine _pollingCoroutine;
        private bool _isPolling = false;
        private bool _firstFrameReceived = false;

        // Stats
        private int _framesReceived = 0;
        private int _errorsCount = 0;
        private float _lastFrameTime = 0f;

        /// <summary>
        /// Inicia el polling de frames del compositor.
        /// </summary>
        public void StartPolling()
        {
            if (string.IsNullOrEmpty(compositorUrl))
            {
                Debug.LogError("HttpSnapshotReceiver: compositorUrl is empty!");
                return;
            }

            if (targetImage == null)
            {
                Debug.LogError("HttpSnapshotReceiver: targetImage is null!");
                return;
            }

            StopPolling();

            _isPolling = true;
            _firstFrameReceived = false;
            _framesReceived = 0;
            _errorsCount = 0;

            _pollingCoroutine = StartCoroutine(PollingLoop());

            Debug.Log($"📸 HttpSnapshotReceiver: Iniciando polling @ {pollingFps} FPS → {compositorUrl}");
        }

        /// <summary>
        /// Detiene el polling.
        /// </summary>
        public void StopPolling()
        {
            if (_pollingCoroutine != null)
            {
                StopCoroutine(_pollingCoroutine);
                _pollingCoroutine = null;
            }

            _isPolling = false;

            Debug.Log($"📸 HttpSnapshotReceiver: Polling detenido (frames: {_framesReceived}, errors: {_errorsCount})");
        }

        /// <summary>
        /// Loop principal de polling.
        /// </summary>
        private IEnumerator PollingLoop()
        {
            float pollInterval = 1f / pollingFps;

            while (_isPolling)
            {
                float startTime = Time.realtimeSinceStartup;

                // Fetch frame
                yield return FetchFrame();

                // Esperar para mantener el FPS deseado
                float elapsed = Time.realtimeSinceStartup - startTime;
                float waitTime = Mathf.Max(0, pollInterval - elapsed);

                if (waitTime > 0)
                {
                    yield return new WaitForSeconds(waitTime);
                }
            }
        }

        /// <summary>
        /// Fetch un frame del compositor vía HTTP.
        /// </summary>
        private IEnumerator FetchFrame()
        {
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(compositorUrl))
            {
                request.timeout = (int)requestTimeout;

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    // Obtener textura del response
                    Texture2D texture = DownloadHandlerTexture.GetContent(request);

                    if (texture != null)
                    {
                        // Actualizar textura
                        if (_currentTexture != null)
                        {
                            Destroy(_currentTexture);
                        }

                        _currentTexture = texture;

                        // Mostrar en RawImage
                        if (targetImage != null)
                        {
                            targetImage.texture = _currentTexture;
                            targetImage.color = Color.white; // Asegurar que sea visible
                        }

                        // Stats
                        _framesReceived++;
                        _lastFrameTime = Time.realtimeSinceStartup;

                        // First frame event
                        if (!_firstFrameReceived)
                        {
                            _firstFrameReceived = true;
                            FirstFrameReceived?.Invoke();

                            Debug.Log($"✅ HttpSnapshotReceiver: Primer frame recibido ({texture.width}x{texture.height})");
                        }
                    }
                    else
                    {
                        HandleError("Failed to decode texture from response");
                    }
                }
                else
                {
                    HandleError($"HTTP error: {request.error}");
                }
            }
        }

        /// <summary>
        /// Maneja errores de conexión.
        /// </summary>
        private void HandleError(string errorMessage)
        {
            _errorsCount++;

            // Log solo cada 10 errores para no spammear
            if (_errorsCount % 10 == 1)
            {
                Debug.LogWarning($"⚠️ HttpSnapshotReceiver: {errorMessage} (errors: {_errorsCount})");
            }

            ConnectionError?.Invoke(errorMessage);
        }

        private void OnDestroy()
        {
            StopPolling();

            if (_currentTexture != null)
            {
                Destroy(_currentTexture);
                _currentTexture = null;
            }
        }

        // Propiedades públicas para inspección
        public bool IsPolling => _isPolling;
        public int FramesReceived => _framesReceived;
        public int ErrorsCount => _errorsCount;
        public float LastFrameTime => _lastFrameTime;
    }
}
