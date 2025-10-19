namespace Sentinel.UI.Core
{
    public interface IAlertConsumer
    {
        void OnAlertReceived(global::Sentinel.V1.Alert alert);
    }
}

