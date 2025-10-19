using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sentinel.UI.Models
{
    /// <summary>
    /// Modelos Unity-friendly mapeados desde tipos Protobuf.
    ///
    /// Los tipos Protobuf generados son excelentes para serialización pero
    /// incómodos para usar en Unity. Estos wrappers proveen:
    /// - Propiedades convenientes (e.g., Vector3 en lugar de {X, Y, Z})
    /// - Métodos helper (ToColor, ToDateTime, etc.)
    /// - Validación de datos
    ///
    /// Mapping:
    ///   Detection (protobuf) → DetectionModel (Unity)
    ///   Alert (protobuf) → AlertModel (Unity)
    ///   Track3D (protobuf) → TrackModel (Unity)
    ///   Health (protobuf) → HealthModel (Unity)
    /// </summary>

    #region Detection Model

    public class DetectionModel
    {
        public string SiteId { get; set; }
        public string CameraId { get; set; }
        public long FrameNumber { get; set; }
        public long TimestampMs { get; set; }

        public string DetectionId { get; set; }
        public string Class { get; set; } // "person", "vehicle", etc.
        public float Confidence { get; set; } // 0.0 - 1.0

        // Bounding box 2D (pixels)
        public Rect BBox { get; set; }

        // Posición 3D (metros, opcional)
        public Vector3? Position3D { get; set; }

        // Metadata adicional
        public Dictionary<string, string> Attributes { get; set; }

        /// <summary>
        /// Convierte desde protobuf Detection.
        /// </summary>
        public static DetectionModel FromProtobuf(global::Sentinel.V1.Detection det)
        {
            if (det == null) return null;

            var model = new DetectionModel
            {
                DetectionId = det.DetectionId ?? "",
                Class = det.Cls ?? "",
                Confidence = det.Conf,
                BBox = new Rect(det.X, det.Y, det.W, det.H),
                Attributes = new Dictionary<string, string>()
            };

            // Copiar FrameKey info
            if (det.Key != null)
            {
                model.SiteId = det.Key.SiteId ?? "";
                model.CameraId = det.Key.CamId ?? "";
                model.FrameNumber = (long)det.Key.Seq;
                model.TimestampMs = det.Key.TsMs;
            }

            // Copiar attributes si existen
            if (det.Attrs != null)
            {
                foreach (var kvp in det.Attrs)
                {
                    model.Attributes[kvp.Key] = kvp.Value;
                }
            }

            // Posición 3D si está disponible
            if (det.HasX3D || det.HasY3D || det.HasZ3D)
            {
                model.Position3D = new Vector3(
                    det.X3D,
                    det.Y3D,
                    det.Z3D
                );
            }

            return model;
        }

        /// <summary>
        /// Retorna DateTime UTC desde timestamp.
        /// </summary>
        public DateTime GetDateTime()
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(TimestampMs).UtcDateTime;
        }

        /// <summary>
        /// Retorna color basado en clase de detección.
        /// </summary>
        public Color GetClassColor()
        {
            switch (Class.ToLower())
            {
                case "person": return new Color(0.2f, 0.8f, 0.3f); // Verde
                case "vehicle": return new Color(0.3f, 0.5f, 1.0f); // Azul
                case "weapon": return new Color(1.0f, 0.2f, 0.2f); // Rojo
                case "fire": return new Color(1.0f, 0.5f, 0.0f); // Naranja
                default: return Color.gray;
            }
        }
    }

    #endregion

    #region Alert Model

    public class AlertModel
    {
        public string AlertId { get; set; }
        public AlertType Type { get; set; }
        public AlertSeverity Severity { get; set; }
        public float Confidence { get; set; }

        public long TimestampMs { get; set; }
        public string SiteId { get; set; }
        public string CameraId { get; set; }

        public string Description { get; set; }
        public string Zone { get; set; }
        public Vector3? Position3D { get; set; }

        public List<string> EvidenceUrls { get; set; }
        public List<string> RecommendedActions { get; set; }

        // Estado de triaje
        public bool Acknowledged { get; set; }
        public string AssignedTo { get; set; }

        /// <summary>
        /// Convierte desde protobuf Alert.
        /// </summary>
        public static AlertModel FromProtobuf(global::Sentinel.V1.Alert alert)
        {
            if (alert == null) return null;

            var model = new AlertModel
            {
                AlertId = alert.AlertId ?? Guid.NewGuid().ToString(),
                Type = MapAlertType(alert.Type),
                Severity = MapSeverityFromFloat(alert.Severity),
                Confidence = alert.Confidence,
                Description = alert.Description ?? "",
                Zone = alert.Zone ?? "",

                EvidenceUrls = new List<string>(),
                RecommendedActions = new List<string>(),

                Acknowledged = false,
                AssignedTo = ""
            };

            // Extract FrameKey info
            if (alert.Key != null)
            {
                model.SiteId = alert.Key.SiteId ?? "";
                model.CameraId = alert.Key.CamId ?? "";
                model.TimestampMs = alert.Key.TsMs;
            }

            // CreatedAt override if available
            if (alert.CreatedAt != null)
            {
                model.TimestampMs = alert.CreatedAt.Seconds * 1000 + alert.CreatedAt.Nanos / 1000000;
            }

            // Position 3D
            if (alert.HasX || alert.HasY || alert.HasZ)
            {
                model.Position3D = new Vector3(alert.X, alert.Y, alert.Z);
            }

            // Evidence URLs
            if (alert.Evidence != null)
            {
                foreach (var evidence in alert.Evidence)
                {
                    if (!string.IsNullOrEmpty(evidence.Uri))
                    {
                        model.EvidenceUrls.Add(evidence.Uri);
                    }
                }
            }

            // Recommended actions
            if (alert.RecommendedActions != null)
            {
                foreach (var action in alert.RecommendedActions)
                {
                    model.RecommendedActions.Add(action.Type.ToString());
                }
            }

            return model;
        }

        private static AlertType MapAlertType(global::Sentinel.V1.Alert.Types.AlertType protoType)
        {
            switch (protoType)
            {
                case global::Sentinel.V1.Alert.Types.AlertType.Fight: return AlertType.Fight;
                case global::Sentinel.V1.Alert.Types.AlertType.Theft: return AlertType.Theft;
                case global::Sentinel.V1.Alert.Types.AlertType.Intrusion: return AlertType.Intrusion;
                case global::Sentinel.V1.Alert.Types.AlertType.Loitering: return AlertType.Loitering;
                case global::Sentinel.V1.Alert.Types.AlertType.Fire: return AlertType.Fire;
                case global::Sentinel.V1.Alert.Types.AlertType.Fall: return AlertType.Fall;
                case global::Sentinel.V1.Alert.Types.AlertType.Weapon: return AlertType.Weapon;
                case global::Sentinel.V1.Alert.Types.AlertType.VehicleSpeeding: return AlertType.VehicleSpeeding;
                case global::Sentinel.V1.Alert.Types.AlertType.CrowdDensity: return AlertType.CrowdDensity;
                default: return AlertType.Unknown;
            }
        }

        private static AlertSeverity MapSeverityFromFloat(float severity)
        {
            if (severity >= 0.8f) return AlertSeverity.Critical;
            if (severity >= 0.6f) return AlertSeverity.Alert;
            if (severity >= 0.3f) return AlertSeverity.Warning;
            return AlertSeverity.Info;
        }

        public DateTime GetDateTime()
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(TimestampMs).UtcDateTime;
        }

        public Color GetSeverityColor()
        {
            switch (Severity)
            {
                case AlertSeverity.Critical: return new Color(0.9f, 0.1f, 0.1f); // Rojo intenso
                case AlertSeverity.Alert: return new Color(1.0f, 0.5f, 0.0f); // Naranja
                case AlertSeverity.Warning: return new Color(1.0f, 0.9f, 0.2f); // Amarillo
                case AlertSeverity.Info: return new Color(0.3f, 0.7f, 1.0f); // Azul
                default: return Color.gray;
            }
        }

        public string GetSeverityLabel()
        {
            return Severity.ToString().ToUpper();
        }
    }

    public enum AlertType
    {
        Unknown,
        Fight,
        Theft,
        Intrusion,
        Loitering,
        Fire,
        Fall,
        Weapon,
        VehicleSpeeding,
        CrowdDensity
    }

    public enum AlertSeverity
    {
        Info,       // 0.0 - 0.3
        Warning,    // 0.3 - 0.6
        Alert,      // 0.6 - 0.8
        Critical    // 0.8 - 1.0
    }

    #endregion

    #region Track Model

    public class TrackModel
    {
        public string TrackId { get; set; }
        public string ObjectClass { get; set; }

        public string SiteId { get; set; }
        public string CameraId { get; set; }

        public Vector3 Position { get; set; }
        public Vector3 Velocity { get; set; }
        public Rect BBox2D { get; set; }

        public TrackState State { get; set; }
        public float Confidence { get; set; }

        public uint Age { get; set; }
        public uint Hits { get; set; }
        public uint TimeSinceUpdate { get; set; }

        /// <summary>
        /// Convierte desde protobuf Track3D.
        /// </summary>
        public static TrackModel FromProtobuf(global::Sentinel.V1.Track3D track)
        {
            if (track == null) return null;

            var model = new TrackModel
            {
                TrackId = track.TrackId ?? "",
                ObjectClass = track.Cls ?? "",
                State = MapTrackStatus(track.Status),
                Confidence = track.Conf,

                Position = new Vector3(track.X, track.Y, track.Z),
                Velocity = new Vector3(track.Vx, track.Vy, track.Vz),
                BBox2D = new Rect(track.BboxX, track.BboxY, track.BboxW, track.BboxH),

                Age = track.Age,
                Hits = track.Hits,
                TimeSinceUpdate = track.TimeSinceUpdate
            };

            // Extract FrameKey info
            if (track.Key != null)
            {
                model.SiteId = track.Key.SiteId ?? "";
                model.CameraId = track.Key.CamId ?? "";
            }

            return model;
        }

        private static TrackState MapTrackStatus(global::Sentinel.V1.Track3D.Types.TrackStatus status)
        {
            switch (status)
            {
                case global::Sentinel.V1.Track3D.Types.TrackStatus.Tentative: return TrackState.Tentative;
                case global::Sentinel.V1.Track3D.Types.TrackStatus.Confirmed: return TrackState.Confirmed;
                case global::Sentinel.V1.Track3D.Types.TrackStatus.Lost: return TrackState.Lost;
                default: return TrackState.Unknown;
            }
        }

        /// <summary>
        /// Retorna color del track basado en velocidad (heatmap).
        /// </summary>
        public Color GetVelocityColor()
        {
            float speed = Velocity.magnitude; // m/s

            if (speed < 0.5f) return Color.green;       // Estático
            if (speed < 1.5f) return Color.yellow;      // Caminando
            if (speed < 3.0f) return new Color(1f, 0.5f, 0f); // Corriendo
            return Color.red;                           // Corriendo rápido
        }
    }

    public enum TrackState
    {
        Unknown,
        Tentative,   // Track recién creado, poca confianza
        Confirmed,   // Track confirmado, múltiples observaciones
        Lost         // Track perdido (sin detecciones recientes)
    }

    #endregion

    #region Health Model

    public class HealthModel
    {
        public string NodeId { get; set; }
        public string NodeType { get; set; }
        public HealthStatus Status { get; set; }

        public long UptimeSec { get; set; }
        public long LastHeartbeatMs { get; set; }

        // Metrics from map<string, float>
        public Dictionary<string, float> Metrics { get; set; }

        /// <summary>
        /// Convierte desde protobuf Health.
        /// </summary>
        public static HealthModel FromProtobuf(global::Sentinel.V1.Health health)
        {
            if (health == null) return null;

            var model = new HealthModel
            {
                NodeId = health.NodeId ?? "",
                NodeType = health.NodeType.ToString(),
                Status = MapHealthStatus(health.Status),
                UptimeSec = (long)health.UptimeSecs,
                Metrics = new Dictionary<string, float>()
            };

            // Convert Timestamp to ms
            if (health.Ts != null)
            {
                model.LastHeartbeatMs = health.Ts.Seconds * 1000 + health.Ts.Nanos / 1000000;
            }

            // Copy metrics
            if (health.Metrics != null)
            {
                foreach (var kvp in health.Metrics)
                {
                    model.Metrics[kvp.Key] = kvp.Value;
                }
            }

            return model;
        }

        private static HealthStatus MapHealthStatus(global::Sentinel.V1.Health.Types.Status status)
        {
            switch (status)
            {
                case global::Sentinel.V1.Health.Types.Status.Healthy: return HealthStatus.Healthy;
                case global::Sentinel.V1.Health.Types.Status.Degraded: return HealthStatus.Degraded;
                case global::Sentinel.V1.Health.Types.Status.Unhealthy: return HealthStatus.Unhealthy;
                case global::Sentinel.V1.Health.Types.Status.Offline: return HealthStatus.Down;
                default: return HealthStatus.Unknown;
            }
        }

        public float GetMetric(string key, float defaultValue = 0f)
        {
            return Metrics.TryGetValue(key, out var value) ? value : defaultValue;
        }

        public float CpuPercent => GetMetric("cpu_percent");
        public float MemoryMb => GetMetric("mem_mb");
        public float FPS => GetMetric("fps");
        public float LatencyMs => GetMetric("latency_ms");

        public DateTime GetLastHeartbeat()
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(LastHeartbeatMs).UtcDateTime;
        }

        public TimeSpan GetUptime()
        {
            return TimeSpan.FromSeconds(UptimeSec);
        }

        public Color GetStatusColor()
        {
            switch (Status)
            {
                case HealthStatus.Healthy: return new Color(0.2f, 0.8f, 0.3f);
                case HealthStatus.Degraded: return new Color(1.0f, 0.9f, 0.2f);
                case HealthStatus.Unhealthy: return new Color(1.0f, 0.5f, 0.0f);
                case HealthStatus.Down: return new Color(0.9f, 0.1f, 0.1f);
                default: return Color.gray;
            }
        }

        /// <summary>
        /// Retorna true si el servicio está caído (sin heartbeat en >30s).
        /// </summary>
        public bool IsStale()
        {
            var age = DateTime.UtcNow - GetLastHeartbeat();
            return age.TotalSeconds > 30;
        }
    }

    public enum HealthStatus
    {
        Unknown,
        Healthy,
        Degraded,
        Unhealthy,
        Down
    }

    #endregion

    #region Camera Model

    /// <summary>
    /// Modelo para configuración y estado de cámara.
    /// </summary>
    public class CameraModel
    {
        public string CameraId { get; set; }
        public string SiteId { get; set; }
        public string DisplayName { get; set; }

        public CameraType Type { get; set; }
        public CameraStatus Status { get; set; }

        public string StreamUrl { get; set; } // RTSP, WebRTC, etc.
        public string SnapshotUrl { get; set; } // HTTP endpoint para snapshot JPEG
        public Vector3 Position { get; set; } // Ubicación 3D
        public Vector3 Orientation { get; set; } // Euler angles

        public float Fov { get; set; } // Field of view (degrees)
        public int Width { get; set; }
        public int Height { get; set; }
        public int Fps { get; set; }

        public bool IsPtz { get; set; } // Pan-Tilt-Zoom capable
        public float CurrentPan { get; set; }
        public float CurrentTilt { get; set; }
        public float CurrentZoom { get; set; }

        public Color GetTypeColor()
        {
            switch (Type)
            {
                case CameraType.Fixed: return new Color(0.3f, 0.7f, 1.0f); // Azul
                case CameraType.Ptz: return new Color(0.8f, 0.3f, 1.0f); // Púrpura
                case CameraType.BodyCam: return new Color(0.2f, 0.9f, 0.4f); // Verde
                case CameraType.Drone: return new Color(1.0f, 0.7f, 0.2f); // Dorado
                default: return Color.gray;
            }
        }
    }

    public enum CameraType
    {
        Fixed,
        Ptz,
        BodyCam,
        Drone,
        Mobile
    }

    public enum CameraStatus
    {
        Online,
        Offline,
        Degraded,
        Maintenance
    }

    #endregion
}
