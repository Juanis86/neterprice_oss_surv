using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using System.Collections;

namespace Sentinel.UI.Test
{
    /// <summary>
    /// Script de prueba simple para diagnosticar visualización de video.
    /// Adjuntar a un GameObject con RawImage para probar.
    /// </summary>
    public class TestVideoDisplay : MonoBehaviour
    {
        [Header("Config")]
        public string compositorUrl = "http://localhost:8081/frame/cam_01";
        public float fps = 10f;

        private RawImage _rawImage;
        private Texture2D _currentTexture;
        private bool _isRunning = false;
        private int _framesReceived = 0;

        void Start()
        {
            // Obtener RawImage del mismo GameObject
            _rawImage = GetComponent<RawImage>();

            if (_rawImage == null)
            {
                Debug.LogError("❌ TestVideoDisplay: No se encontró RawImage en el GameObject!");
                return;
            }

            // Configurar RawImage
            _rawImage.color = Color.white;

            Debug.Log($"🎬 TestVideoDisplay: Iniciando prueba de video desde {compositorUrl}");
            Debug.Log($"📊 TestVideoDisplay: RawImage encontrado - rectTransform: {_rawImage.rectTransform.rect}");

            // Iniciar polling
            _isRunning = true;
            StartCoroutine(PollingLoop());
        }

        void OnDestroy()
        {
            _isRunning = false;
            if (_currentTexture != null)
            {
                Destroy(_currentTexture);
            }
        }

        private IEnumerator PollingLoop()
        {
            float pollInterval = 1f / fps;

            while (_isRunning)
            {
                float startTime = Time.realtimeSinceStartup;

                yield return FetchFrame();

                float elapsed = Time.realtimeSinceStartup - startTime;
                float waitTime = Mathf.Max(0, pollInterval - elapsed);

                if (waitTime > 0)
                {
                    yield return new WaitForSeconds(waitTime);
                }
            }
        }

        private IEnumerator FetchFrame()
        {
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(compositorUrl))
            {
                request.timeout = 5;

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    // Obtener textura
                    Texture2D texture = DownloadHandlerTexture.GetContent(request);

                    if (texture != null)
                    {
                        // Destruir textura anterior
                        if (_currentTexture != null)
                        {
                            Destroy(_currentTexture);
                        }

                        _currentTexture = texture;

                        // Asignar al RawImage
                        _rawImage.texture = _currentTexture;
                        _rawImage.color = Color.white;

                        _framesReceived++;

                        if (_framesReceived == 1)
                        {
                            Debug.Log($"✅ TestVideoDisplay: Primer frame recibido! Tamaño: {texture.width}x{texture.height}");
                            Debug.Log($"   RawImage rect: {_rawImage.rectTransform.rect}");
                            Debug.Log($"   RawImage enabled: {_rawImage.enabled}");
                            Debug.Log($"   RawImage gameObject active: {_rawImage.gameObject.activeInHierarchy}");
                            Debug.Log($"   Canvas: {_rawImage.canvas?.name ?? "NULL"}");
                        }
                        else if (_framesReceived % 100 == 0)
                        {
                            Debug.Log($"📊 TestVideoDisplay: {_framesReceived} frames recibidos");
                        }
                    }
                    else
                    {
                        Debug.LogError($"❌ TestVideoDisplay: Failed to decode texture");
                    }
                }
                else
                {
                    Debug.LogError($"❌ TestVideoDisplay: HTTP error - {request.error}");
                }
            }
        }
    }
}
