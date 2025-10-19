using Sentinel.UI.Models;

namespace Sentinel.UI.Components
{
    /// <summary>
    /// Adaptador no genérico para usar VirtualList con AlertModel en Unity (evita MonoBehaviours genéricos).
    /// </summary>
    public class VirtualAlertList : VirtualList<AlertModel>
    {
    }
}

