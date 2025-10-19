using System;
using System.Threading.Tasks;
using UnityEngine;
using Sentinel.UI.Services;
using Sentinel.UI.Utils;

namespace Sentinel.UI.Core
{
    /// <summary>
    /// Bootstrap principal del dashboard Sentinel.
    ///
    /// Responsabilidades:
    /// 1. Inicializar servicios core (MainThreadDispatcher, NatsWsClient, GrpcApiClient)
    /// 2. Cargar configuración desde PlayerPrefs o archivo
    /// 3. Conectar a backend (NATS, gRPC)
    /// 4. Inicializar ScreenManager y ThemeManager
    /// 5. Suscribirse a eventos críticos
    /// 6. Mostrar splash screen → pantalla inicial
    ///
    /// Orden de inicialización:
    ///   1. MainThreadDispatcher (singleton auto-creado)
    ///   2. ThemeManager (colores, fuentes)
    ///   3. NatsWsClient (conectar a WebSocket)
    ///   4. GrpcApiClient (ready para queries)
    ///   5. ScreenManager (navegar a Situación)
    ///
    /// Uso:
    ///   Adjuntar a un GameObject en la escena SentinelDashboard.
    ///   Se ejecuta automáticamente en Awake/Start.
    /// </summary>
    public class UIBootstrap : MonoBehaviour
    {
        [Header("Backend Configuration")]
        [Tooltip("Modo offline: funciona sin backend (usa datos mock)")]
        public bool offlineMode = true;  // ✅ MODO OFFLINE por defecto

        [Tooltip("WebSocket URL del gateway NATS")]
        public string natsWsUrl = "ws://localhost:8765/ws";

        [Tooltip("gRPC endpoint para consultas sincrónicas")]
        public string grpcEndpoint = "localhost:50051";

        [Tooltip("Usar WebRTC en lugar de snapshots (requiere plugin / soporte)")]
        public bool useWebRTCStreaming = false;

        [Tooltip("NATS native endpoint para eventos de IA")]
        public string natsNativeUrl = "nats://localhost:4222";

        [Header("Startup Settings")]
        [Tooltip("Mostrar splash screen al iniciar")]
        public bool showSplashScreen = true;

        [Tooltip("Duración del splash screen (segundos)")]
        public float splashDurationSec = 2.0f;

        [Tooltip("Pantalla inicial después del splash")]
        public string initialScreen = "Situacion";

        [Header("Debug")]
        [Tooltip("Habilitar logs verbose")]
        public bool verboseLogging = true;

        // Servicios core
        private NatsWsClient _natsClient;
        private ScreenManager _screenManager;
        private ThemeManager _themeManager;

        // Estado
        private bool _isInitialized = false;
        private BootstrapState _state = BootstrapState.NotStarted;

        private void Awake()
        {
            // ENFORCEMENT: Garantizar modo offline por defecto (desarrollo)
            // Para conectar al backend, cambiar manualmente a false en Inspector
            if (!offlineMode)
            {
                Debug.LogWarning("⚠️ offlineMode está desactivado. Para desarrollo, se recomienda modo offline.");
                Debug.LogWarning("   Si necesitas el backend, asegúrate de que esté ejecutándose.");
            }
            else
            {
                Debug.Log("📴 Modo Offline activado - Dashboard usará datos mock");
            }

            // Asegurar que MainThreadDispatcher existe
            var dispatcher = MainThreadDispatcher.Instance;
            if (dispatcher == null)
            {
                Debug.LogError("❌ UIBootstrap: MainThreadDispatcher no encontrado!");
                return;
            }

            // Configuración Unity
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0; // Desactivar VSync para control manual de FPS
            Application.runInBackground = true; // En build, mantener streaming activo

            // Configuración de catálogo de streams
            StreamDemoCatalog.UseWebRTCStreaming = useWebRTCStreaming;

            if (verboseLogging)
            {
                Debug.Log("🚀 UIBootstrap: Iniciando dashboard Sentinel...");
            }
        }

        private async void Start()
        {
            try
            {
                await InitializeAsync();
            }
            catch (Exception ex)
            {
                Debug.LogError($"❌ UIBootstrap: Error fatal durante inicialización: {ex.Message}\n{ex.StackTrace}");
                _state = BootstrapState.Failed;
            }
        }

        /// <summary>
        /// Inicialización asíncrona del sistema.
        /// </summary>
        private async Task InitializeAsync()
        {
            _state = BootstrapState.Initializing;

            // Paso 1: Splash Screen
            if (showSplashScreen)
            {
                ShowSplashScreen();
                await Task.Delay((int)(splashDurationSec * 1000));
                HideSplashScreen();
            }

            // Paso 2: ThemeManager
            _state = BootstrapState.LoadingTheme;
            await InitializeThemeManager();

            // Paso 3: Backend Services
            _state = BootstrapState.ConnectingBackend;
            await InitializeBackendServices();

            // Paso 4: ScreenManager
            _state = BootstrapState.LoadingScreens;
            await InitializeScreenManager();

            // Paso 5: Suscripciones NATS
            _state = BootstrapState.SubscribingEvents;
            await SubscribeToEvents();

            // Paso 6: Navegar a pantalla inicial
            _state = BootstrapState.Ready;
            _screenManager?.NavigateTo(initialScreen);

            _isInitialized = true;

            if (verboseLogging)
            {
                Debug.Log("✅ UIBootstrap: Inicialización completa!");
                Debug.Log($"   - NATS WebSocket: {(_natsClient?.IsConnected == true ? "Conectado" : "Desconectado")}");
                Debug.Log($"   - gRPC: Configurado ({grpcEndpoint})");
                Debug.Log($"   - Pantalla inicial: {initialScreen}");
            }
        }

        /// <summary>
        /// Inicializa ThemeManager con paleta Modern Glass.
        /// </summary>
        private async Task InitializeThemeManager()
        {
            if (verboseLogging) Debug.Log("🎨 Inicializando ThemeManager...");

            var themeGO = new GameObject("ThemeManager");
            themeGO.transform.SetParent(transform);
            _themeManager = themeGO.AddComponent<ThemeManager>();

            await Task.CompletedTask;
        }

        /// <summary>
        /// Conecta a backend (NATS WebSocket + gRPC).
        /// </summary>
        private async Task InitializeBackendServices()
        {
            if (offlineMode)
            {
                if (verboseLogging) Debug.Log("📴 Modo Offline - Usando datos mock (sin backend)");
                await Task.CompletedTask;
                return;
            }

            if (verboseLogging) Debug.Log("🔌 Conectando a backend...");

            // NATS WebSocket
            _natsClient = new NatsWsClient(natsWsUrl);

            try
            {
                await _natsClient.ConnectAsync();

                if (_natsClient.IsConnected)
                {
                    Debug.Log($"✅ Conectado a NATS WebSocket: {natsWsUrl}");
                }
                else
                {
                    Debug.LogWarning($"⚠️ NATS WebSocket no conectado, reintentando en background...");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"⚠️ Error conectando a NATS: {ex.Message}");
            }

            // gRPC no se usa - Unity se comunica vía WebSocket con el gateway
            Debug.Log("ℹ️ gRPC Client no utilizado (comunicación via WebSocket)");
        }

        /// <summary>
        /// Inicializa ScreenManager para navegación entre pantallas.
        /// </summary>
        private async Task InitializeScreenManager()
        {
            if (verboseLogging) Debug.Log("📱 Inicializando ScreenManager...");

            var screenGO = new GameObject("ScreenManager");
            screenGO.transform.SetParent(transform);
            _screenManager = screenGO.AddComponent<ScreenManager>();

            // Inicializar con servicios
            _screenManager.Initialize(_natsClient, _themeManager);

            await Task.CompletedTask;
        }

        /// <summary>
        /// Suscribe a eventos NATS críticos.
        /// </summary>
        private async Task SubscribeToEvents()
        {
            if (verboseLogging) Debug.Log("📡 Suscribiendo a eventos NATS...");

            if (_natsClient == null || !_natsClient.IsConnected)
            {
                Debug.LogWarning("⚠️ NATS no conectado, saltando suscripciones");
                return;
            }

            // Suscripción a detecciones (todas las cámaras)
            await _natsClient.Subscribe<global::Sentinel.V1.Detection>("events.detection.>", OnDetectionReceived);

            // Suscripción a alertas
            await _natsClient.Subscribe<global::Sentinel.V1.Alert>("events.alert.>", OnAlertReceived);

            // Suscripción a tracks 3D
            await _natsClient.Subscribe<global::Sentinel.V1.Track3D>("events.track.>", OnTrackReceived);

            // Suscripción a health updates
            await _natsClient.Subscribe<global::Sentinel.V1.Health>("events.health.>", OnHealthReceived);

            Debug.Log("✅ Suscripciones NATS activas");
        }

        #region Event Handlers

        private void OnDetectionReceived(global::Sentinel.V1.Detection detection)
        {
            if (verboseLogging && UnityEngine.Random.value < 0.01f) // Log 1% para no spammear
            {
                Debug.Log($"📦 Detection: {detection.Cls} @ {detection.Conf:F2} (cam: {detection.Key?.CamId})");
            }

            // El ScreenManager distribuirá a las pantallas correspondientes
            _screenManager?.OnDetectionReceived(detection);
        }

        private void OnAlertReceived(global::Sentinel.V1.Alert alert)
        {
            Debug.Log($"🚨 Alert: {alert.Type} severity={alert.Severity:F2} (cam: {alert.Key?.CamId})");

            _screenManager?.OnAlertReceived(alert);
        }

        private void OnTrackReceived(global::Sentinel.V1.Track3D track)
        {
            if (verboseLogging && UnityEngine.Random.value < 0.05f) // Log 5%
            {
                Debug.Log($"🎯 Track: {track.TrackId} state={track.Status}");
            }

            _screenManager?.OnTrackReceived(track);
        }

        private void OnHealthReceived(global::Sentinel.V1.Health health)
        {
            if (verboseLogging)
            {
                float latP95 = health.Metrics.ContainsKey("latency_ms") ? health.Metrics["latency_ms"] : 0f;
                Debug.Log($"💚 Health: {health.NodeId} status={health.Status} latency={latP95:F1}ms");
            }

            _screenManager?.OnHealthReceived(health);
        }

        #endregion

        #region Splash Screen

        private GameObject _splashGO;

        private void ShowSplashScreen()
        {
            // Crear splash screen simple
            _splashGO = new GameObject("SplashScreen");
            var canvas = _splashGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // Al frente

            var canvasScaler = _splashGO.AddComponent<UnityEngine.UI.CanvasScaler>();
            canvasScaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasScaler.referenceResolution = new Vector2(1920, 1080);

            // Fondo oscuro
            var bgGO = new GameObject("Background");
            bgGO.transform.SetParent(_splashGO.transform, false);
            var bgImage = bgGO.AddComponent<UnityEngine.UI.Image>();
            bgImage.color = new Color(0.05f, 0.05f, 0.08f, 1f); // Dark blue
            bgImage.rectTransform.anchorMin = Vector2.zero;
            bgImage.rectTransform.anchorMax = Vector2.one;
            bgImage.rectTransform.sizeDelta = Vector2.zero;

            // Texto "SENTINEL"
            var textGO = new GameObject("Text");
            textGO.transform.SetParent(_splashGO.transform, false);
            var text = textGO.AddComponent<UnityEngine.UI.Text>();
            text.text = "SENTINEL\nDASHBOARD";
            // Unity 2022.3+ usa LegacyRuntime.ttf en lugar de LegacyRuntime.ttf
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 64;
            text.color = new Color(0.2f, 0.8f, 1.0f, 1f); // Cyan
            text.alignment = TextAnchor.MiddleCenter;
            text.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            text.rectTransform.sizeDelta = new Vector2(800, 200);

            if (verboseLogging) Debug.Log("📺 Splash screen mostrado");
        }

        private void HideSplashScreen()
        {
            if (_splashGO != null)
            {
                Destroy(_splashGO);
                _splashGO = null;
                if (verboseLogging) Debug.Log("📺 Splash screen ocultado");
            }
        }

        #endregion

        private void OnDestroy()
        {
            // Cleanup
            _natsClient?.Dispose();

            Debug.Log("🔚 UIBootstrap destruido");
        }

        // Propiedades públicas para acceso externo
        public NatsWsClient NatsClient => _natsClient;
        public ScreenManager ScreenManager => _screenManager;
        public ThemeManager ThemeManager => _themeManager;
        public bool IsInitialized => _isInitialized;
        public BootstrapState State => _state;
    }

    /// <summary>
    /// Estados de inicialización del bootstrap.
    /// </summary>
    public enum BootstrapState
    {
        NotStarted,
        Initializing,
        LoadingTheme,
        ConnectingBackend,
        LoadingScreens,
        SubscribingEvents,
        Ready,
        Failed
    }
}
