using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Sentinel.UI.Models;

namespace Sentinel.UI.Components
{
    /// <summary>
    /// Controlador para un tile de video con overlays de detecciones.
    ///
    /// Features:
    /// - Pooling de overlays (bounding boxes) para evitar GC
    /// - Actualización diferencial (solo cambios)
    /// - Límite de overlays visibles (max 20 por tile)
    /// - Colores por clase de detección
    /// - Labels con confianza
    ///
    /// Performance:
    /// - Pooling: O(1) obtener overlay del pool
    /// - Diff update: solo actualiza overlays que cambiaron
    /// - GC: 0 allocations en steady state (reusa GameObjects)
    ///
    /// Uso:
    ///   videoTile.SetCameraId("cam_fixed_01");
    ///   videoTile.UpdateDetections(detectionsList);
    /// </summary>
    public class VideoTileController : MonoBehaviour
    {
        // Buffer de detecciones efímeras (TTL) para pintar overlays dinámicos
        private struct TimedDetection { public DetectionModel det; public float expiresAt; }
        private readonly List<TimedDetection> _realtime = new List<TimedDetection>(32);
        private float _nextRealtimeRefresh = 0f;
        private const float REALTIME_REFRESH_INTERVAL = 0.05f; // 20 FPS overlays
        public void SetWebRTCUrl(string url)
        {
            // Asegurar que existe el videoImage (child GameObject)
            if (videoImage == null)
            {
                Debug.LogError("VideoTileController: videoImage is null, cannot add WebRTC receiver");
                return;
            }

            if (string.IsNullOrEmpty(url))
            {
                if (_webrtcReceiver != null)
                {
                    Destroy(_webrtcReceiver);
                    _webrtcReceiver = null;
                }

                videoImage.texture = null;
                videoImage.color = new Color(0.15f, 0.15f, 0.2f, 1f);
                ShowStatus("Sin señal");
                return;
            }

            // Agregar WebRTCReceiver al child GameObject que tiene RawImage
            if (_webrtcReceiver == null)
            {
                _webrtcReceiver = videoImage.gameObject.AddComponent<WebRTCVideoReceiver>();
                _webrtcReceiver.FirstFrameReceived += () => HideStatus();
                _webrtcReceiver.ConnectionError += (err) => ShowStatus("Sin señal");
            }

            // Configurar URL y iniciar conexión
            ShowStatus("Conectando...");
            _webrtcReceiver.webrtcUrl = url;
            _webrtcReceiver.StartConnection();
        }

        public void SetCompositorUrl(string url)
        {
            // Asegurar que existe el videoImage
            if (videoImage == null)
            {
                Debug.LogError("VideoTileController: videoImage is null, cannot add HTTP receiver");
                return;
            }

            if (string.IsNullOrEmpty(url))
            {
                if (_httpReceiver != null)
                {
                    Destroy(_httpReceiver);
                    _httpReceiver = null;
                }

                videoImage.texture = null;
                videoImage.color = new Color(0.15f, 0.15f, 0.2f, 1f);
                ShowStatus("Sin señal");
                return;
            }

            // Agregar HttpSnapshotReceiver al GameObject que tiene RawImage
            if (_httpReceiver == null)
            {
                _httpReceiver = videoImage.gameObject.AddComponent<HttpSnapshotReceiver>();
                _httpReceiver.targetImage = videoImage;
                _httpReceiver.FirstFrameReceived += () => HideStatus();
                _httpReceiver.ConnectionError += (err) => ShowStatus("Error: " + err);
            }

            // Configurar URL y iniciar polling
            ShowStatus("Cargando...");
            _httpReceiver.compositorUrl = url;
            _httpReceiver.StartPolling();
        }

        [Header("Configuration")]
        [Tooltip("ID de la cámara asociada")]
        public string cameraId = "";

        [Tooltip("Máximo de overlays visibles simultáneos")]
        public int maxOverlays = 20;

        [Header("UI References")]
        public RawImage videoImage;
        public TMP_Text labelText;

        // Pooling
        private List<GameObject> _activeOverlays;
        private Stack<GameObject> _pooledOverlays;

        // Estado actual
        private List<DetectionModel> _currentDetections;

        // Prefab de overlay (creado dinámicamente)
        private GameObject _overlayPrefab;

        // WebRTC receiver (para streaming en tiempo real)
        private WebRTCVideoReceiver _webrtcReceiver;

        // HTTP Snapshot receiver (para frames del compositor)
        private HttpSnapshotReceiver _httpReceiver;

        // Overlay de estado (cargando / sin señal)
        private GameObject _statusOverlay;
        private TMP_Text _statusText;

        private void Awake()
        {
            _activeOverlays = new List<GameObject>();
            _pooledOverlays = new Stack<GameObject>();
            _currentDetections = new List<DetectionModel>();

            CreateOverlayPrefab();
            InitializeUI();
        }

        private void LateUpdate()
        {
            // Refrescar overlays efímeros a 20 Hz
            if (Time.time >= _nextRealtimeRefresh)
            {
                _nextRealtimeRefresh = Time.time + REALTIME_REFRESH_INTERVAL;
                if (_realtime.Count > 0)
                {
                    for (int i = _realtime.Count - 1; i >= 0; i--)
                    {
                        if (Time.time >= _realtime[i].expiresAt)
                            _realtime.RemoveAt(i);
                    }
                    if (_realtime.Count > 0)
                    {
                        _tmp.Clear();
                        for (int i = 0; i < _realtime.Count; i++) _tmp.Add(_realtime[i].det);
                        UpdateDetections(_tmp);
                    }
                    else
                    {
                        ClearOverlays();
                    }
                }
            }
        }

        private static readonly List<DetectionModel> _tmp = new List<DetectionModel>(32);

        /// <summary>
        /// Agrega una detección efímera y la muestra durante ttlSec.
        /// </summary>
        public void ShowDetection(Sentinel.UI.Models.DetectionModel detection, float ttlSec = 0.7f)
        {
            if (detection == null) return;
            var td = new TimedDetection { det = detection, expiresAt = Time.time + Mathf.Max(0.05f, ttlSec) };
            _realtime.Add(td);
        }

        /// <summary>
        /// Crea el prefab de overlay (bounding box).
        /// </summary>
        private void CreateOverlayPrefab()
        {
            _overlayPrefab = new GameObject("OverlayPrefab");
            _overlayPrefab.SetActive(false);

            // Neon border image
            var image = _overlayPrefab.AddComponent<Image>();
            var neon = _overlayPrefab.AddComponent<NeonBBox>();
            neon.baseColor = new Color(0.2f, 0.8f, 1f, 1f);
            neon.fillAlpha = 0.08f;
            neon.thickness = 0.025f;
            neon.cornerRadius = 0.12f;
            neon.glow = 0.9f;
            neon.dash = 8f;
            neon.dashSpeed = 2.0f;

            var rect = _overlayPrefab.GetComponent<RectTransform>();
            // Anclar al vértice superior-izquierdo del RawImage para coordenadas UI (x hacia derecha, y hacia abajo)
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1); // Top-left

            // Outline ya no es necesario; el glow lo maneja el shader

            // Label para clase + confidence
            var labelGO = new GameObject("Label");

            // Fondo para label (GameObject separado)
            var labelBgGO = new GameObject("LabelBackground");
            labelBgGO.transform.SetParent(_overlayPrefab.transform, false);
            var labelBg = labelBgGO.AddComponent<Image>();
            labelBg.color = new Color(0, 0, 0, 0.7f);

            var labelBgRect = labelBgGO.GetComponent<RectTransform>();
            labelBgRect.anchorMin = new Vector2(0, 1);
            labelBgRect.anchorMax = new Vector2(0, 1);
            labelBgRect.pivot = new Vector2(0, 1);
            labelBgRect.sizeDelta = new Vector2(120, 20);
            labelBgRect.anchoredPosition = new Vector2(2, -2);

            // Texto encima del fondo
            labelGO.transform.SetParent(labelBgGO.transform, false);
            var labelText = labelGO.AddComponent<TextMeshProUGUI>();
            labelText.enableAutoSizing = true;
            labelText.fontSizeMin = 10;
            labelText.fontSizeMax = 16;
            labelText.color = Color.white;
            labelText.alignment = TextAlignmentOptions.TopLeft;
            if (Sentinel.UI.Core.ThemeManager.Instance != null && Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont != null)
            {
                labelText.font = Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont;
            }

            var labelRect = labelGO.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.sizeDelta = Vector2.zero;
            labelRect.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// Inicializa UI del tile.
        /// </summary>
        private void InitializeUI()
        {
            // Agregar borde visible al tile root (para debugging)
            var tileImage = gameObject.AddComponent<UnityEngine.UI.Image>();
            tileImage.color = new Color(0.2f, 0.2f, 0.25f, 1f);

            var outline = gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0.3f, 0.5f, 0.8f, 1f);
            outline.effectDistance = new Vector2(2, -2);

            // Video image (placeholder)
            if (videoImage == null)
            {
                var videoGO = new GameObject("VideoImage");
                videoGO.transform.SetParent(transform, false);
                videoImage = videoGO.AddComponent<RawImage>();

                var videoRect = videoImage.rectTransform;
                videoRect.anchorMin = Vector2.zero;
                videoRect.anchorMax = Vector2.one;
                videoRect.offsetMin = new Vector2(5, 5);
                videoRect.offsetMax = new Vector2(-5, -5);

                // Placeholder color gris oscuro
                videoImage.color = new Color(0.15f, 0.15f, 0.2f, 1f);
            }

            // Label text (camera ID)
            if (labelText == null)
            {
                // Crear fondo primero
                var labelBgGO = new GameObject("CameraLabelBg");
                labelBgGO.transform.SetParent(transform, false);
                var labelBg = labelBgGO.AddComponent<Image>();
                labelBg.color = new Color(0, 0, 0, 0.6f);

                var labelBgRect = labelBgGO.GetComponent<RectTransform>();
                labelBgRect.anchorMin = new Vector2(0, 1);
                labelBgRect.anchorMax = new Vector2(1, 1);
                labelBgRect.pivot = new Vector2(0, 1);
                labelBgRect.sizeDelta = new Vector2(0, 25);
                labelBgRect.anchoredPosition = new Vector2(5, -5);

            // Texto como hijo del fondo
            var labelGO = new GameObject("CameraLabel");
            labelGO.transform.SetParent(labelBgGO.transform, false);
                labelText = labelGO.AddComponent<TextMeshProUGUI>();
                
                labelText.enableAutoSizing = true;
                labelText.fontSizeMin = 12;
                labelText.fontSizeMax = 20;
                labelText.color = Color.white;
                labelText.alignment = TextAlignmentOptions.Left;
                if (Sentinel.UI.Core.ThemeManager.Instance != null && Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont != null)
                {
                    labelText.font = Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont;
                }

                var labelRect = labelText.rectTransform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.sizeDelta = Vector2.zero;
                labelRect.anchoredPosition = new Vector2(5, 0);
            }

            // Overlay de estado
            CreateStatusOverlay();
            ShowStatus("Sin señal");

            UpdateLabel();
        }

        /// <summary>
        /// Establece el ID de la cámara.
        /// </summary>
        public void SetCameraId(string camId)
        {
            cameraId = camId;
            UpdateLabel();
        }

        /// <summary>
        /// Actualiza el label del tile.
        /// </summary>
        private void UpdateLabel()
        {
            if (labelText != null)
            {
                labelText.text = string.IsNullOrEmpty(cameraId) ? "No Camera" : cameraId;
            }
        }

        /// <summary>
        /// Actualiza las detecciones visibles (diff update).
        /// </summary>
        public void UpdateDetections(List<DetectionModel> detections)
        {
            if (detections == null || detections.Count == 0)
            {
                ClearOverlays();
                return;
            }

            // Limitar a maxOverlays
            int count = Mathf.Min(detections.Count, maxOverlays);

            // Desactivar overlays sobrantes
            for (int i = count; i < _activeOverlays.Count; i++)
            {
                ReturnToPool(_activeOverlays[i]);
            }

            if (_activeOverlays.Count > count)
            {
                _activeOverlays.RemoveRange(count, _activeOverlays.Count - count);
            }

            // Actualizar o crear overlays
            for (int i = 0; i < count; i++)
            {
                GameObject overlay;

                if (i < _activeOverlays.Count)
                {
                    overlay = _activeOverlays[i];
                }
                else
                {
                    overlay = GetFromPool();
                    _activeOverlays.Add(overlay);
                }

                UpdateOverlay(overlay, detections[i]);
            }

            _currentDetections.Clear();
            _currentDetections.AddRange(detections);
        }

        /// <summary>
        /// Actualiza un overlay con una detección.
        /// </summary>
        private void UpdateOverlay(GameObject overlay, DetectionModel detection)
        {
            var rect = overlay.GetComponent<RectTransform>();
            var image = overlay.GetComponent<Image>();
            var neon = overlay.GetComponent<NeonBBox>();

            // Posición y tamaño (normalizado 0-1 → píxeles)
            var parentRect = videoImage.rectTransform.rect;

            // Interpretar BBox como normalizado [0,1] relativo a la textura mostrada
            float x = detection.BBox.x * parentRect.width;
            float y = (1 - detection.BBox.y) * parentRect.height; // origen UI arriba-izq
            float w = detection.BBox.width * parentRect.width;
            float h = detection.BBox.height * parentRect.height;

            // Clamp a los límites del contenedor
            w = Mathf.Max(1, Mathf.Min(w, parentRect.width - x));
            h = Mathf.Max(1, Mathf.Min(h, y));

            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);

            // Color por clase (aplicado al shader de neón)
            Color color = detection.GetClassColor();
            if (neon != null)
            {
                float fillA = Mathf.Lerp(0.06f, 0.18f, Mathf.Clamp01(detection.Confidence));
                neon.SetColor(color, fillA);
                // Grosor/Glow sutiles por confianza
                neon.thickness = Mathf.Lerp(0.015f, 0.035f, Mathf.Clamp01(detection.Confidence));
                neon.glow = Mathf.Lerp(0.6f, 1.2f, Mathf.Clamp01(detection.Confidence));
                neon.Apply();
            }

            // Label
            var labelText = overlay.GetComponentInChildren<TextMeshProUGUI>();
            if (labelText != null)
            {
                labelText.text = $"{detection.Class.ToUpper()}  {detection.Confidence:P0}";
            }

            overlay.SetActive(true);
        }

        /// <summary>
        /// Obtiene un overlay del pool (o crea uno nuevo).
        /// </summary>
        private GameObject GetFromPool()
        {
            GameObject overlay;

            if (_pooledOverlays.Count > 0)
            {
                overlay = _pooledOverlays.Pop();
            }
            else
            {
                overlay = Instantiate(_overlayPrefab, videoImage.transform);
            }

            overlay.SetActive(true);
            return overlay;
        }

        /// <summary>
        /// Retorna un overlay al pool.
        /// </summary>
        private void ReturnToPool(GameObject overlay)
        {
            overlay.SetActive(false);
            _pooledOverlays.Push(overlay);
        }

        /// <summary>
        /// Limpia todos los overlays visibles.
        /// </summary>
        public void ClearOverlays()
        {
            foreach (var overlay in _activeOverlays)
            {
                ReturnToPool(overlay);
            }

            _activeOverlays.Clear();
            _currentDetections.Clear();
        }

        /// <summary>
        /// Establece la textura del video.
        /// </summary>
        public void SetVideoTexture(Texture texture)
        {
            if (videoImage != null)
            {
                videoImage.texture = texture;
            }
        }

        /// <summary>
        /// Actualiza el texto del label sin cambiar el identificador interno.
        /// </summary>
        public void SetLabelText(string text)
        {
            if (labelText != null)
            {
                labelText.text = text;
            }
        }

        private void CreateStatusOverlay()
        {
            _statusOverlay = new GameObject("StatusOverlay");
            _statusOverlay.transform.SetParent(transform, false);
            var img = _statusOverlay.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.45f);

            var rect = _statusOverlay.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var textGO = new GameObject("StatusText");
            textGO.transform.SetParent(_statusOverlay.transform, false);
            _statusText = textGO.AddComponent<TextMeshProUGUI>();
            _statusText.text = "";
            _statusText.alignment = TextAlignmentOptions.Center;
            _statusText.color = Color.white;
            _statusText.enableAutoSizing = true;
            _statusText.fontSizeMin = 14;
            _statusText.fontSizeMax = 28;
            if (Sentinel.UI.Core.ThemeManager.Instance != null && Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont != null)
            {
                _statusText.font = Sentinel.UI.Core.ThemeManager.Instance.DefaultTMPFont;
            }

            var textRect = _statusText.rectTransform;
            textRect.anchorMin = new Vector2(0.5f, 0.5f);
            textRect.anchorMax = new Vector2(0.5f, 0.5f);
            textRect.anchoredPosition = Vector2.zero;
            textRect.sizeDelta = new Vector2(400, 60);

            _statusOverlay.SetActive(false);
        }

        private void ShowStatus(string message)
        {
            if (_statusOverlay == null) return;
            _statusText.text = message;
            _statusOverlay.SetActive(true);
        }

        private void HideStatus()
        {
            if (_statusOverlay == null) return;
            _statusOverlay.SetActive(false);
        }

        private void OnDestroy()
        {
            // Limpiar pool
            while (_pooledOverlays.Count > 0)
            {
                var overlay = _pooledOverlays.Pop();
                if (overlay != null)
                {
                    #if UNITY_EDITOR
                    if (!Application.isPlaying)
                        DestroyImmediate(overlay);
                    else
                        Destroy(overlay);
                    #else
                    Destroy(overlay);
                    #endif
                }
            }

            foreach (var overlay in _activeOverlays)
            {
                if (overlay != null)
                {
                    #if UNITY_EDITOR
                    if (!Application.isPlaying)
                        DestroyImmediate(overlay);
                    else
                        Destroy(overlay);
                    #else
                    Destroy(overlay);
                    #endif
                }
            }

            if (_overlayPrefab != null)
            {
                #if UNITY_EDITOR
                if (!Application.isPlaying)
                    DestroyImmediate(_overlayPrefab);
                else
                    Destroy(_overlayPrefab);
                #else
                Destroy(_overlayPrefab);
                #endif
            }
        }

        #region Snapshot Loading

        private string _snapshotUrl;
        private bool _isLoadingSnapshot = false;
        private float _nextSnapshotTime = 0f;
        private const float SNAPSHOT_INTERVAL = 2f; // Actualizar cada 2 segundos

        /// <summary>
        /// Configura la URL del snapshot y comienza la carga automática.
        /// </summary>
        public void SetSnapshotUrl(string url)
        {
            _snapshotUrl = url;
            if (!string.IsNullOrEmpty(url))
            {
                // Cargar inmediatamente
                StartCoroutine(LoadSnapshotCoroutine());
            }
        }

        private void Update()
        {
            // Auto-refresh de snapshots cada N segundos
            if (!string.IsNullOrEmpty(_snapshotUrl) && !_isLoadingSnapshot)
            {
                if (Time.time >= _nextSnapshotTime)
                {
                    _nextSnapshotTime = Time.time + SNAPSHOT_INTERVAL;
                    StartCoroutine(LoadSnapshotCoroutine());
                }
            }
        }

        /// <summary>
        /// Carga un snapshot desde HTTP y lo asigna al RawImage.
        /// </summary>
        private System.Collections.IEnumerator LoadSnapshotCoroutine()
        {
            if (_isLoadingSnapshot || string.IsNullOrEmpty(_snapshotUrl))
                yield break;

            _isLoadingSnapshot = true;

            using (var www = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(_snapshotUrl))
            {
                yield return www.SendWebRequest();

                if (www.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    var texture = UnityEngine.Networking.DownloadHandlerTexture.GetContent(www);
                    if (videoImage != null && texture != null)
                    {
                        videoImage.texture = texture;
                        videoImage.color = Color.white; // Remove placeholder tint
                    }
                }
                else
                {
                    // Error loading - mantener placeholder o última imagen
                    Debug.LogWarning($"⚠️  Error loading snapshot for {cameraId}: {www.error}");
                }
            }

            _isLoadingSnapshot = false;
        }

        #endregion

        // Propiedades públicas
        public int ActiveOverlaysCount => _activeOverlays.Count;
        public int PoolSize => _pooledOverlays.Count;
        public string CameraId => cameraId;
    }
}
