using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Sentinel.UI.Core;
using Sentinel.UI.Components;
using Sentinel.UI.Models;
// using Sentinel.UI.Core; // removed duplicate

namespace Sentinel.UI.Screens
{
    /// <summary>
    /// Pantalla de Cámaras - Vista completa de todas las cámaras.
    ///
    /// Layout:
    /// ┌─────────────────────────────────────────┐
    /// │ [Wall] [Lista] [PTZ] [Playback]  <Layouts> │
    /// ├─────────────────────────────────────────┤
    /// │                                         │
    /// │         Grid de Cámaras                 │
    /// │         (Layout seleccionable)          │
    /// │                                         │
    /// └─────────────────────────────────────────┘
    ///
    /// Subtabs:
    /// - Wall: Grid de todas las cámaras
    /// - Lista: Lista vertical con detalles
    /// - PTZ: Control de cámaras PTZ
    /// - Playback: Reproducción de grabaciones
    ///
    /// Layouts disponibles:
    /// - 2×2 (4 cámaras grandes)
    /// - 3×3 (9 cámaras medianas)
    /// - 4×4 (16 cámaras pequeñas)
    /// - 2×4 (8 cámaras ISO 11064 compliant)
    ///
    /// Performance:
    /// - Solo renderiza tiles visibles
    /// - Pooling de VideoTileControllers
    /// - Actualización diferencial
    /// </summary>
    public class CamarasScreen : MonoBehaviour, IDetectionConsumer
    {
        [Header("Services")]
        private ThemeManager _themeManager;

        [Header("UI")]
        private GameObject _subtabBar;
        private GameObject _layoutButtons;
        private GameObject _contentArea;

        // Subtabs
        private enum Subtab { Wall, Lista, PTZ, Playback }
        private Subtab _currentSubtab = Subtab.Wall;

        // Layouts
        public enum CameraLayout
        {
            Grid2x2,   // 4 tiles (grandes)
            Grid3x3,   // 9 tiles (medianas)
            Grid4x4,   // 16 tiles (pequeñas)
            Grid2x4    // 8 tiles (ISO 11064)
        }

        private CameraLayout _currentLayout = CameraLayout.Grid2x4;

        // Video tiles
        private List<VideoTileController> _activeTiles;
        private System.Collections.Generic.Dictionary<string, VideoTileController> _visibleTilesByCameraId;
        private Stack<VideoTileController> _tilesPool;

        // Camera data
        private List<CameraModel> _cameras;

        public void Initialize(ThemeManager themeManager)
        {
            _themeManager = themeManager;
            _activeTiles = new List<VideoTileController>();
            _tilesPool = new Stack<VideoTileController>();
            _cameras = new List<CameraModel>();
            _visibleTilesByCameraId = new System.Collections.Generic.Dictionary<string, VideoTileController>();

            // Mock camera data
            CreateMockCameras();

            CreateLayout();
            SwitchToSubtab(Subtab.Wall);

            Debug.Log("✅ CamarasScreen inicializada");
        }

        /// <summary>
        /// Crea datos mock de cámaras.
        /// </summary>
        private void CreateMockCameras()
        {
            var demoSources = StreamDemoCatalog.Sources;
            int realCamCount = demoSources.Length;
            int maxCams = 16;

            for (int i = 1; i <= maxCams; i++)
            {
                if (i <= realCamCount)
                {
                    var source = demoSources[i - 1];
                    _cameras.Add(new CameraModel
                    {
                        CameraId = source.CameraId,
                        DisplayName = source.DisplayName,
                        Type = Sentinel.UI.Models.CameraType.Fixed,
                        Status = Sentinel.UI.Models.CameraStatus.Online,
                        StreamUrl = StreamDemoCatalog.UseWebRTCStreaming ? source.WebRtcUrl : null,
                        SnapshotUrl = StreamDemoCatalog.UseWebRTCStreaming ? null : source.SnapshotUrl,
                        Width = 1920,
                        Height = 1080,
                        Fps = 30
                    });
                }
                else
                {
                    string camId = $"mock{i:D2}";
                    _cameras.Add(new CameraModel
                    {
                        CameraId = camId,
                        DisplayName = $"Cámara {i} (Mock)",
                        Type = Sentinel.UI.Models.CameraType.Fixed,
                        Status = Sentinel.UI.Models.CameraStatus.Offline,
                        StreamUrl = null,
                        SnapshotUrl = null,
                        Width = 1920,
                        Height = 1080,
                        Fps = 30
                    });
                }
            }
        }

        /// <summary>
        /// Crea el layout de la pantalla.
        /// </summary>
        private void CreateLayout()
        {
            // Subtab bar (top)
            CreateSubtabBar();

            // Layout buttons (top-right)
            CreateLayoutButtons();

            // Content area (main)
            CreateContentArea();
        }

        /// <summary>
        /// Crea la barra de subtabs.
        /// </summary>
        private void CreateSubtabBar()
        {
            _subtabBar = new GameObject("SubtabBar");
            _subtabBar.transform.SetParent(transform, false);

            var rect = _subtabBar.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0.7f, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, 50);

            var bg = _subtabBar.AddComponent<Image>();
            bg.color = _themeManager?.GetColor("surface") ?? new Color(0.1f, 0.1f, 0.15f, 0.95f);

            var layout = _subtabBar.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 5;
            layout.padding = new RectOffset(10, 10, 5, 5);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;

            // Crear botones de subtabs
            string[] subtabNames = { "Wall", "Lista", "PTZ", "Playback" };
            for (int i = 0; i < subtabNames.Length; i++)
            {
                Subtab subtab = (Subtab)i;
                CreateSubtabButton(subtabNames[i], subtab);
            }
        }

        /// <summary>
        /// Crea un botón de subtab.
        /// </summary>
        private void CreateSubtabButton(string label, Subtab subtab)
        {
            var buttonGO = new GameObject($"Subtab_{label}");
            buttonGO.transform.SetParent(_subtabBar.transform, false);

            var button = buttonGO.AddComponent<Button>();
            var image = buttonGO.AddComponent<Image>();
            image.color = new Color(0.15f, 0.18f, 0.22f, 1f);

            var textGO = new GameObject("Text");
            textGO.transform.SetParent(buttonGO.transform, false);
            var text = textGO.AddComponent<Text>();
            text.text = label;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 14;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;

            var textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;

            button.onClick.AddListener(() => SwitchToSubtab(subtab));
        }

        /// <summary>
        /// Crea los botones de layout.
        /// </summary>
        private void CreateLayoutButtons()
        {
            _layoutButtons = new GameObject("LayoutButtons");
            _layoutButtons.transform.SetParent(transform, false);

            var rect = _layoutButtons.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.7f, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(1, 1);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, 50);

            var bg = _layoutButtons.AddComponent<Image>();
            bg.color = _themeManager?.GetColor("surface") ?? new Color(0.1f, 0.1f, 0.15f, 0.95f);

            var layout = _layoutButtons.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 5;
            layout.padding = new RectOffset(10, 10, 10, 10);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;

            // Label
            var labelGO = new GameObject("Label");
            labelGO.transform.SetParent(_layoutButtons.transform, false);
            var labelText = labelGO.AddComponent<Text>();
            labelText.text = "Layout:";
            labelText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelText.fontSize = 14;
            labelText.color = _themeManager?.GetTextColor("onSurface") ?? Color.white;
            labelText.alignment = TextAnchor.MiddleRight;

            var labelRect = labelText.rectTransform;
            labelRect.sizeDelta = new Vector2(60, 30);

            // Botones de layout
            CreateLayoutButton("2×2", CameraLayout.Grid2x2);
            CreateLayoutButton("3×3", CameraLayout.Grid3x3);
            CreateLayoutButton("4×4", CameraLayout.Grid4x4);
            CreateLayoutButton("2×4", CameraLayout.Grid2x4);
        }

        /// <summary>
        /// Crea un botón de layout.
        /// </summary>
        private void CreateLayoutButton(string label, CameraLayout layout)
        {
            var buttonGO = new GameObject($"Layout_{label}");
            buttonGO.transform.SetParent(_layoutButtons.transform, false);

            var button = buttonGO.AddComponent<Button>();
            var image = buttonGO.AddComponent<Image>();
            image.color = new Color(0.15f, 0.18f, 0.22f, 1f);

            var textGO = new GameObject("Text");
            textGO.transform.SetParent(buttonGO.transform, false);
            var text = textGO.AddComponent<Text>();
            text.text = label;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 12;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;

            var textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;

            button.onClick.AddListener(() => SwitchLayout(layout));
        }

        /// <summary>
        /// Crea el área de contenido.
        /// </summary>
        private void CreateContentArea()
        {
            _contentArea = new GameObject("ContentArea");
            _contentArea.transform.SetParent(transform, false);

            var rect = _contentArea.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = new Vector2(1, 1);
            rect.offsetMin = new Vector2(0, 0);      // Bottom
            rect.offsetMax = new Vector2(0, -50);    // Top (espacio para subtabs)
        }

        /// <summary>
        /// Cambia a un subtab específico.
        /// </summary>
        private void SwitchToSubtab(Subtab subtab)
        {
            _currentSubtab = subtab;

            // Limpiar content area
            ClearContentArea();

            switch (subtab)
            {
                case Subtab.Wall:
                    ShowWallView();
                    break;

                case Subtab.Lista:
                    ShowListView();
                    break;

                case Subtab.PTZ:
                    ShowPTZView();
                    break;

                case Subtab.Playback:
                    ShowPlaybackView();
                    break;
            }

            Debug.Log($"📱 CamarasScreen: Cambiado a subtab {subtab}");
        }

        /// <summary>
        /// Muestra la vista Wall (grid de cámaras).
        /// </summary>
        private void ShowWallView()
        {
            int count = GetLayoutTileCount(_currentLayout);
            (int cols, int rows) = GetLayoutDimensions(_currentLayout);

            var gridContainer = new GameObject("WallGrid");
            gridContainer.transform.SetParent(_contentArea.transform, false);

            var gridRect = gridContainer.AddComponent<RectTransform>();
            gridRect.anchorMin = Vector2.zero;
            gridRect.anchorMax = Vector2.one;
            gridRect.sizeDelta = Vector2.zero;

            var gridLayout = gridContainer.AddComponent<GridLayoutGroup>();

            // Calcular tamaño de tiles con aspecto 16:9
            float sp = _themeManager != null ? _themeManager.Spacing : 10f;
            var areaRect = _contentArea.GetComponent<RectTransform>().rect;
            float availWidth = areaRect.width - (cols + 1) * sp;
            float availHeight = areaRect.height - (rows + 1) * sp;

            float maxTileWidthByWidth = availWidth / cols;
            float maxTileHeightByHeight = availHeight / rows;

            // Intento por ancho primero
            float tileWidth = maxTileWidthByWidth;
            float tileHeight = tileWidth * 9f / 16f;
            // Si no entra, ajustar por alto
            if (tileHeight > maxTileHeightByHeight)
            {
                tileHeight = maxTileHeightByHeight;
                tileWidth = tileHeight * 16f / 9f;
            }

            gridLayout.cellSize = new Vector2(tileWidth, tileHeight);
            gridLayout.spacing = new Vector2(sp, sp);
            int si = Mathf.RoundToInt(sp);
            gridLayout.padding = new RectOffset(si, si, si, si);
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = cols;

            // Crear tiles
            for (int i = 0; i < count && i < _cameras.Count; i++)
            {
                var tile = GetTileFromPool();
                tile.transform.SetParent(gridContainer.transform, false);
                var camera = _cameras[i];
                tile.SetCameraId(camera.CameraId);
                tile.SetLabelText($"{camera.CameraId} · {camera.DisplayName}");

                // Configurar WebRTC según disponibilidad
                if (StreamDemoCatalog.UseWebRTCStreaming && !string.IsNullOrEmpty(camera.StreamUrl))
                {
                    tile.SetWebRTCUrl(camera.StreamUrl);
                }
                else
                {
                    tile.SetWebRTCUrl(null);
                    tile.SetSnapshotUrl(camera.SnapshotUrl);
                }

                _activeTiles.Add(tile);
                _visibleTilesByCameraId[camera.CameraId] = tile;
            }

            Debug.Log($"📺 Wall view: {count} tiles ({cols}×{rows})");
        }

        /// <summary>
        /// Muestra la vista de lista.
        /// </summary>
        private void ShowListView()
        {
            var scrollGO = new GameObject("CameraList");
            scrollGO.transform.SetParent(_contentArea.transform, false);

            var scrollRect = scrollGO.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;

            // Viewport
            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollGO.transform, false);
            var viewportRect = viewport.AddComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.sizeDelta = Vector2.zero;
            viewport.AddComponent<Mask>();
            viewport.AddComponent<Image>().color = new Color(0, 0, 0, 0.01f);

            // Content
            var content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            var contentRect = content.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1);
            contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1);
            contentRect.sizeDelta = new Vector2(0, _cameras.Count * 120);

            var vlg = content.AddComponent<VerticalLayoutGroup>();
            float sp = _themeManager != null ? _themeManager.Spacing : 10f;
            vlg.spacing = sp * 0.5f;
            int si = Mathf.RoundToInt(sp);
            vlg.padding = new RectOffset(si, si, si, si);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;

            // Crear items de lista
            foreach (var camera in _cameras)
            {
                CreateCameraListItem(content.transform, camera);
            }

            Debug.Log($"📋 Lista view: {_cameras.Count} cámaras");
        }

        /// <summary>
        /// Crea un item de la lista de cámaras.
        /// </summary>
        private void CreateCameraListItem(Transform parent, CameraModel camera)
        {
            var itemGO = new GameObject($"CameraItem_{camera.CameraId}");
            itemGO.transform.SetParent(parent, false);

            var rect = itemGO.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0, 110);

            var bg = itemGO.AddComponent<Image>();
            _themeManager?.ApplyGlassEffect(itemGO);

            // Camera ID
            var idText = CreateTextElement(itemGO.transform, "ID", camera.DisplayName, 16, FontStyle.Bold);
            var idRect = idText.rectTransform;
            idRect.anchorMin = new Vector2(0, 1);
            idRect.anchorMax = new Vector2(0.3f, 1);
            int si2 = Mathf.RoundToInt(_themeManager != null ? _themeManager.Spacing : 10f);
            idRect.offsetMin = new Vector2(si2, -30);
            idRect.offsetMax = new Vector2(0, -10);

            // Status
            var statusText = CreateTextElement(itemGO.transform, "Status", camera.Status.ToString(), 14, FontStyle.Normal);
            statusText.color = camera.Status == CameraStatus.Online
                ? (_themeManager?.GetColor("success") ?? Color.green)
                : (_themeManager?.GetColor("error") ?? Color.red);

            var statusRect = statusText.rectTransform;
            statusRect.anchorMin = new Vector2(0.3f, 1);
            statusRect.anchorMax = new Vector2(0.5f, 1);
            statusRect.offsetMin = new Vector2(si2, -30);
            statusRect.offsetMax = new Vector2(0, -10);

            // Details
            string details = $"{camera.Width}×{camera.Height} @ {camera.Fps}fps\n{camera.Type}";
            var detailsText = CreateTextElement(itemGO.transform, "Details", details, 12, FontStyle.Normal);
            detailsText.color = _themeManager?.GetTextColor("onSurfaceSecondary") ?? Color.gray;

            var detailsRect = detailsText.rectTransform;
            detailsRect.anchorMin = new Vector2(0, 0);
            detailsRect.anchorMax = new Vector2(1, 1);
            detailsRect.offsetMin = new Vector2(si2, si2);
            detailsRect.offsetMax = new Vector2(-si2, -(si2 + 30));
        }

        /// <summary>
        /// Muestra la vista PTZ (placeholder).
        /// </summary>
        private void ShowPTZView()
        {
            CreatePlaceholder("Control PTZ\n(FASE 4 pendiente)");
        }

        /// <summary>
        /// Muestra la vista Playback (placeholder).
        /// </summary>
        private void ShowPlaybackView()
        {
            CreatePlaceholder("Reproducción\n(FASE 4 pendiente)");
        }

        /// <summary>
        /// Crea un placeholder visual.
        /// </summary>
        private void CreatePlaceholder(string message)
        {
            var placeholderGO = new GameObject("Placeholder");
            placeholderGO.transform.SetParent(_contentArea.transform, false);

            var rect = placeholderGO.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            var text = placeholderGO.AddComponent<Text>();
            text.text = message;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 32;
            text.color = new Color(0.3f, 0.3f, 0.3f, 1f);
            text.alignment = TextAnchor.MiddleCenter;
        }

        /// <summary>
        /// Cambia el layout del grid.
        /// </summary>
        private void SwitchLayout(CameraLayout layout)
        {
            _currentLayout = layout;

            if (_currentSubtab == Subtab.Wall)
            {
                SwitchToSubtab(Subtab.Wall); // Refrescar vista
            }

            Debug.Log($"📐 Layout cambiado a {layout}");
        }

        /// <summary>
        /// Limpia el área de contenido.
        /// </summary>
        private void ClearContentArea()
        {
            // Retornar tiles al pool
            foreach (var tile in _activeTiles)
            {
                ReturnTileToPool(tile);
            }
            _activeTiles.Clear();
            _visibleTilesByCameraId.Clear();

            // Destruir otros children
            foreach (Transform child in _contentArea.transform)
            {
                Destroy(child.gameObject);
            }
        }

        /// <summary>
        /// Obtiene un tile del pool.
        /// </summary>
        private VideoTileController GetTileFromPool()
        {
            if (_tilesPool.Count > 0)
            {
                var tile = _tilesPool.Pop();
                tile.gameObject.SetActive(true);
                return tile;
            }

            var prefab = Resources.Load<GameObject>("Prefabs/VideoTile");
            GameObject tileGO;
            if (prefab != null)
            {
                tileGO = Instantiate(prefab);
            }
            else
            {
                tileGO = new GameObject("VideoTile");
                tileGO.AddComponent<RectTransform>();
                tileGO.AddComponent<VideoTileController>();
            }
            return tileGO.GetComponent<VideoTileController>();
        }

        /// <summary>
        /// Retorna un tile al pool.
        /// </summary>
        private void ReturnTileToPool(VideoTileController tile)
        {
            tile.gameObject.SetActive(false);
            tile.ClearOverlays();
            _tilesPool.Push(tile);
        }

        // IDetectionConsumer: pintar overlay si el tile está visible
        public void OnDetectionReceived(DetectionModel detection)
        {
            if (detection == null || string.IsNullOrEmpty(detection.CameraId)) return;
            VideoTileController tile;
            if (_visibleTilesByCameraId != null && _visibleTilesByCameraId.TryGetValue(detection.CameraId, out tile) && tile != null)
            {
                tile.ShowDetection(detection, 0.8f);
            }
        }

        /// <summary>
        /// Retorna el número de tiles para un layout.
        /// </summary>
        private int GetLayoutTileCount(CameraLayout layout)
        {
            switch (layout)
            {
                case CameraLayout.Grid2x2: return 4;
                case CameraLayout.Grid3x3: return 9;
                case CameraLayout.Grid4x4: return 16;
                case CameraLayout.Grid2x4: return 8;
                default: return 8;
            }
        }

        /// <summary>
        /// Retorna las dimensiones de un layout.
        /// </summary>
        private (int cols, int rows) GetLayoutDimensions(CameraLayout layout)
        {
            switch (layout)
            {
                case CameraLayout.Grid2x2: return (2, 2);
                case CameraLayout.Grid3x3: return (3, 3);
                case CameraLayout.Grid4x4: return (4, 4);
                case CameraLayout.Grid2x4: return (4, 2);
                default: return (4, 2);
            }
        }

        /// <summary>
        /// Helper para crear texto.
        /// </summary>
        private Text CreateTextElement(Transform parent, string name, string content, int fontSize, FontStyle style)
        {
            var textGO = new GameObject(name);
            textGO.transform.SetParent(parent, false);

            var text = textGO.AddComponent<Text>();
            text.text = content;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = _themeManager?.GetTextColor("onSurface") ?? Color.white;
            text.alignment = TextAnchor.UpperLeft;

            return text;
        }

        private void OnDestroy()
        {
            // Limpiar pool
            while (_tilesPool.Count > 0)
            {
                var tile = _tilesPool.Pop();
                if (tile != null) Destroy(tile.gameObject);
            }
        }
    }
}
