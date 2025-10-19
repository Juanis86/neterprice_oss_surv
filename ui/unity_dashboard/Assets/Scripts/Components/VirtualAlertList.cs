using Nexus.UI.Models;

namespace Nexus.UI.Components
{
    /// <summary>
    /// Adaptador no genérico para usar VirtualList con AlertModel en Unity (evita MonoBehaviours genéricos).
    /// </summary>
    public class VirtualAlertList : VirtualList<AlertModel>
    {
    }
}

