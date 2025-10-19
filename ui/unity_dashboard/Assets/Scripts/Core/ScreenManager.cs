using System;
using System.Collections.Generic;
using UnityEngine;
using Sentinel.UI.Services;

namespace Sentinel.UI.Core
{
    /// <summary>
    /// Gestor de navegación entre las 9 pantallas del dashboard.
    ///
    /// Pantallas disponibles:
    /// 1. Situacion - Vista general con KPIs y video wall
    /// 2. Camaras - Grid de cámaras con layouts múltiples (2×2, 3×3, 4×4)
    /// 3. Incidentes - Triaje de alertas con priorización
    /// 4. Mapa - Vista topográfica 2D con tracks
    /// 5. Agentes - Estado de dispositivos edge
    /// 6. Analitica - Dashboards de métricas históricas
    /// 7. Salud - Monitoreo de servicios (latencias, throughput)
    /// 8. Reportes - Generación de informes
    /// 9. Ajustes - Configuración y reglas de alertas
    ///
    /// Navegación:
    /// - Tabs horizontales en la parte superior
    /// - Shortcuts de teclado: F1-F9
    /// - API programática: NavigateTo("Camaras")
    ///
    /// Arquitectura:
    ///   ScreenManager
    ///   ├── Tab Navigation UI
    ///   ├── Screen Container (solo 1 activo a la vez)
    ///   └── Event Distribution (NATS → Screens activas)
    ///
    /// Uso:
    ///   screenManager.NavigateTo("Incidentes");
    ///   screenManager.OnAlertReceived(alert); // Distribuye a pantallas relevantes
    /// </summary>
    public class ScreenManager : MonoBehaviour
    {
        [Header("Screen Configuration")]
        [Tooltip("Canvas raíz para las pantallas")]
        public Canvas rootCanvas;

        // Servicios inyectados por UIBootstrap
        private NatsWsClient _natsClient;
        private ThemeManager _themeManager;

        // Pantallas instanciadas
        private Dictionary<string, GameObject> _screens;
        private string _currentScreen;

        // UI de navegación
        private GameObject _tabsContainer;
        private Dictionary<string, UnityEngine.UI.Button> _tabButtons;

        // Definición de pantallas
        private readonly string[] SCREEN_NAMES = new string[]
        {
            "Situacion",
            "Camaras",
            "Incidentes",
            "Mapa",
            "Agentes",
            "Analitica",
            "Salud",
            "Reportes",
            "Ajustes"
        };

        public void Initialize(NatsWsClient natsClient, ThemeManager themeManager)
        {
            _natsClient = natsClient;
            _themeManager = themeManager;

            CreateRootCanvas();
            CreateTabNavigation();
            InstantiateScreens();

            // Activar la primera pantalla por defecto
            NavigateTo("Situacion");

            Debug.Log("✅ ScreenManager inicializado con 9 pantallas");
        }

        /// <summary>
        /// Crea el Canvas raíz para las pantallas.
        /// </summary>
        private void CreateRootCanvas()
        {
            if (rootCanvas == null)
            {
                var canvasGO = new GameObject("DashboardCanvas");
                canvasGO.transform.SetParent(transform);

                rootCanvas = canvasGO.AddComponent<Canvas>();
                rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;

                var scaler = canvasGO.AddComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;

                canvasGO.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            }
        }

        /// <summary>
        /// Crea la barra de navegación con tabs.
        /// </summary>
        private void CreateTabNavigation()
        {
            _tabsContainer = new GameObject("TabsContainer");
            _tabsContainer.transform.SetParent(rootCanvas.transform, false);

            var tabsRect = _tabsContainer.AddComponent<RectTransform>();
            tabsRect.anchorMin = new Vector2(0, 1);
            tabsRect.anchorMax = new Vector2(1, 1);
            tabsRect.pivot = new Vector2(0.5f, 1);
            tabsRect.sizeDelta = new Vector2(0, 60); // 60px altura
            tabsRect.anchoredPosition = Vector2.zero;

            // Fondo de tabs
            var tabsBg = _tabsContainer.AddComponent<UnityEngine.UI.Image>();
            tabsBg.color = _themeManager?.GetColor("surface") ?? new Color(0.08f, 0.1f, 0.12f, 0.95f);

            // Layout horizontal para tabs
            var layout = _tabsContainer.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 4;
            layout.padding = new RectOffset(10, 10, 5, 5);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            // Crear botones de tabs
            _tabButtons = new Dictionary<string, UnityEngine.UI.Button>();

            for (int i = 0; i < SCREEN_NAMES.Length; i++)
            {
                string screenName = SCREEN_NAMES[i];
                var tabButton = CreateTabButton(screenName, i);
                _tabButtons[screenName] = tabButton;
            }
        }

        /// <summary>
        /// Crea un botón de tab individual.
        /// </summary>
        private UnityEngine.UI.Button CreateTabButton(string screenName, int index)
        {
            var buttonGO = new GameObject($"Tab_{screenName}");
            buttonGO.transform.SetParent(_tabsContainer.transform, false);

            var button = buttonGO.AddComponent<UnityEngine.UI.Button>();

            // Background del botón
            var image = buttonGO.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(0.12f, 0.15f, 0.18f, 0.8f);

            // Texto del botón
            var textGO = new GameObject("Text");
            textGO.transform.SetParent(buttonGO.transform, false);
            var text = textGO.AddComponent<UnityEngine.UI.Text>();
            text.text = $"{screenName}\n(F{index + 1})";
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 14;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;

            var textRect = textGO.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;

            // Click handler
            button.onClick.AddListener(() => NavigateTo(screenName));

            return button;
        }

        /// <summary>
        /// Instancia todas las pantallas (desactivadas inicialmente).
        /// </summary>
        private void InstantiateScreens()
        {
            _screens = new Dictionary<string, GameObject>();

            var containerGO = new GameObject("ScreensContainer");
            containerGO.transform.SetParent(rootCanvas.transform, false);

            var containerRect = containerGO.AddComponent<RectTransform>();
            containerRect.anchorMin = new Vector2(0, 0);
            containerRect.anchorMax = new Vector2(1, 1);
            containerRect.offsetMin = new Vector2(0, 0); // Bottom
            containerRect.offsetMax = new Vector2(0, -60); // Top (espacio para tabs)

            foreach (var screenName in SCREEN_NAMES)
            {
                var screenGO = new GameObject($"Screen_{screenName}");
                screenGO.transform.SetParent(containerGO.transform, false);

                var screenRect = screenGO.AddComponent<RectTransform>();
                screenRect.anchorMin = Vector2.zero;
                screenRect.anchorMax = Vector2.one;
                screenRect.sizeDelta = Vector2.zero;

                // Agregar fondo
                var bg = screenGO.AddComponent<UnityEngine.UI.Image>();
                bg.color = _themeManager?.GetColor("background") ?? new Color(0.05f, 0.05f, 0.08f, 1f);

                // Agregar componente de pantalla según el nombre
                AddScreenComponent(screenGO, screenName);

                screenGO.SetActive(false); // Desactivar inicialmente
                _screens[screenName] = screenGO;
            }
        }

        /// <summary>
        /// Agrega el componente de pantalla correspondiente.
        /// </summary>
        private void AddScreenComponent(GameObject screenGO, string screenName)
        {
            switch (screenName)
            {
                case "Situacion":
                    var situacion = screenGO.AddComponent<Sentinel.UI.Screens.SituacionScreen>();
                    situacion.Initialize(_natsClient, _themeManager);
                    break;

                case "Camaras":
                    var camaras = screenGO.AddComponent<Sentinel.UI.Screens.CamarasScreen>();
                    camaras.Initialize(_themeManager);
                    break;

                case "Incidentes":
                    var incidentes = screenGO.AddComponent<Sentinel.UI.Screens.IncidentesScreen>();
                    incidentes.Initialize(_themeManager);
                    break;

                case "Salud":
                    var salud = screenGO.AddComponent<Sentinel.UI.Screens.SaludScreen>();
                    salud.Initialize(_themeManager);
                    break;

                case "Mapa":
                    // Evitar dependencia de compilación dura por si el script no está presente
                    var mapaType = System.Type.GetType("Sentinel.UI.Screens.MapaScreen, Assembly-CSharp");
                    if (mapaType != null)
                    {
                        var comp = screenGO.AddComponent(mapaType) as MonoBehaviour;
                        var initMethod = mapaType.GetMethod("Initialize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (initMethod != null)
                        {
                            initMethod.Invoke(comp, new object[] { _themeManager });
                        }
                    }
                    else
                    {
                        var labelMap = new GameObject("PlaceholderLabel");
                        labelMap.transform.SetParent(screenGO.transform, false);
                        var labelMapText = labelMap.AddComponent<UnityEngine.UI.Text>();
                        labelMapText.text = "Mapa\n\n(Script MapaScreen no encontrado)";
                        labelMapText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                        labelMapText.fontSize = 48;
                        labelMapText.color = new Color(0.8f, 0.2f, 0.2f, 1f);
                        labelMapText.alignment = TextAnchor.MiddleCenter;
                        var lrect = labelMap.GetComponent<RectTransform>();
                        lrect.anchorMin = Vector2.zero;
                        lrect.anchorMax = Vector2.one;
                        lrect.sizeDelta = Vector2.zero;
                    }
                    break;

                default:
                    // Pantallas no implementadas aún - mostrar placeholder
                    var label = new GameObject("PlaceholderLabel");
                    label.transform.SetParent(screenGO.transform, false);
                    var labelText = label.AddComponent<UnityEngine.UI.Text>();
                    labelText.text = $"{screenName}\n\n(Pantalla en desarrollo)";
                    labelText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    labelText.fontSize = 48;
                    labelText.color = new Color(0.3f, 0.3f, 0.3f, 1f);
                    labelText.alignment = TextAnchor.MiddleCenter;

                    var labelRect = label.GetComponent<RectTransform>();
                    labelRect.anchorMin = Vector2.zero;
                    labelRect.anchorMax = Vector2.one;
                    labelRect.sizeDelta = Vector2.zero;
                    break;
            }
        }

        /// <summary>
        /// Navega a una pantalla específica.
        /// </summary>
        public void NavigateTo(string screenName)
        {
            if (!_screens.ContainsKey(screenName))
            {
                Debug.LogWarning($"⚠️ ScreenManager: Pantalla '{screenName}' no existe");
                return;
            }

            // Desactivar pantalla actual
            if (!string.IsNullOrEmpty(_currentScreen) && _screens.ContainsKey(_currentScreen))
            {
                _screens[_currentScreen].SetActive(false);
                UpdateTabButtonState(_currentScreen, false);
            }

            // Activar nueva pantalla
            _screens[screenName].SetActive(true);
            UpdateTabButtonState(screenName, true);

            _currentScreen = screenName;

            Debug.Log($"📱 ScreenManager: Navegado a {screenName}");
        }

        /// <summary>
        /// Actualiza el estado visual del botón de tab.
        /// </summary>
        private void UpdateTabButtonState(string screenName, bool active)
        {
            if (_tabButtons.ContainsKey(screenName))
            {
                var button = _tabButtons[screenName];
                var image = button.GetComponent<UnityEngine.UI.Image>();

                if (active)
                {
                    image.color = _themeManager?.GetColor("primary") ?? new Color(0.2f, 0.6f, 1.0f, 1f);
                }
                else
                {
                    image.color = new Color(0.12f, 0.15f, 0.18f, 0.8f);
                }
            }
        }

        private void Update()
        {
            // Shortcuts de teclado F1-F9
            for (int i = 0; i < SCREEN_NAMES.Length && i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.F1 + i))
                {
                    NavigateTo(SCREEN_NAMES[i]);
                }
            }
        }

        #region Event Distribution

        /// <summary>
        /// Distribuye detección recibida a pantallas relevantes.
        /// </summary>
        public void OnDetectionReceived(global::Sentinel.V1.Detection detection)
        {
            if (detection == null) return;
            var model = Sentinel.UI.Models.DetectionModel.FromProtobuf(detection);
            if (model == null) return;

            // Entregar a cualquier pantalla que implemente IDetectionConsumer
            foreach (var kv in _screens)
            {
                var screenGO = kv.Value;
                if (screenGO == null) continue;
                var consumer = screenGO.GetComponent<IDetectionConsumer>();
                if (consumer != null)
                {
                    consumer.OnDetectionReceived(model);
                }
            }
        }

        /// <summary>
        /// Distribuye alerta recibida a pantallas relevantes.
        /// </summary>
        public void OnAlertReceived(global::Sentinel.V1.Alert alert)
        {
            foreach (var kv in _screens)
            {
                var screenGO = kv.Value;
                if (screenGO == null) continue;
                var consumer = screenGO.GetComponent<IAlertConsumer>();
                if (consumer != null)
                {
                    consumer.OnAlertReceived(alert);
                }
            }
            Debug.Log($"🚨 ScreenManager: Alerta distribuida - {alert?.Type}");
        }

        /// <summary>
        /// Distribuye track 3D recibido a pantallas relevantes.
        /// </summary>
        public void OnTrackReceived(global::Sentinel.V1.Track3D track)
        {
            foreach (var kv in _screens)
            {
                var screenGO = kv.Value;
                if (screenGO == null) continue;
                var consumer = screenGO.GetComponent<ITrackConsumer>();
                if (consumer != null)
                {
                    consumer.OnTrackReceived(track);
                }
            }
        }

        /// <summary>
        /// Distribuye health update a pantallas relevantes.
        /// </summary>
        public void OnHealthReceived(global::Sentinel.V1.Health health)
        {
            foreach (var kv in _screens)
            {
                var screenGO = kv.Value;
                if (screenGO == null) continue;
                var consumer = screenGO.GetComponent<IHealthConsumer>();
                if (consumer != null)
                {
                    consumer.OnHealthReceived(health);
                }
            }
        }

        #endregion

        // Propiedades públicas
        public string CurrentScreen => _currentScreen;
        public IReadOnlyList<string> AvailableScreens => SCREEN_NAMES;
    }
}
