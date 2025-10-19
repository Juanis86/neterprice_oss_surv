using Sentinel.UI.Models;

namespace Sentinel.UI.Core
{
    /// <summary>
    /// Contrato para pantallas que consumen detecciones en tiempo real
    /// para mostrar overlays, contadores, etc.
    /// </summary>
    public interface IDetectionConsumer
    {
        void OnDetectionReceived(DetectionModel detection);
    }
}

