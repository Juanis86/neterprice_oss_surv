using UnityEngine;
using UnityEngine.UI;
using System.Collections;

namespace Nexus.Core
{
    public class NexusSplashScreen : MonoBehaviour
    {
        public Image logoImage;
        public Text versionText;
        public float displayDuration = 3f;
        
        void Start()
        {
            if (versionText != null)
            {
                versionText.text = "NEXUS Corp v1.0.0-alpha";
            }
            Invoke("HideSplash", displayDuration);
        }
        
        void HideSplash()
        {
            gameObject.SetActive(false);
        }
    }
}
