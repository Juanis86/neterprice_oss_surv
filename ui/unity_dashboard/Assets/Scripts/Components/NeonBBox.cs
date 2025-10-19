using UnityEngine;
using UnityEngine.UI;

namespace Sentinel.UI.Components
{
    /// <summary>
    /// Aplica un material de borde redondeado con glow tipo "neón" a un Image UI.
    /// Permite parametrizar color, grosor, radio, glow y animación de dash.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class NeonBBox : MonoBehaviour
    {
        public Color baseColor = new Color(0.2f, 0.8f, 1f, 1f);
        [Range(0f,1f)] public float fillAlpha = 0.12f;
        [Range(0f,0.2f)] public float thickness = 0.03f;
        [Range(0f,0.5f)] public float cornerRadius = 0.15f;
        [Range(0f,2f)] public float glow = 0.8f;
        [Range(0f,20f)] public float dash = 0.0f;
        [Range(-10f,10f)] public float dashSpeed = 2.0f;

        private static Shader _shader;
        private Material _mat;
        private Image _image;

        private void Awake()
        {
            _image = GetComponent<Image>();
            if (_shader == null)
            {
                _shader = Shader.Find("UI/NeonRoundedRect");
            }

            if (_mat == null && _shader != null)
            {
                _mat = new Material(_shader);
                _mat.hideFlags = HideFlags.DontSave;
            }

            if (_image != null && _mat != null)
            {
                _image.material = _mat;
                // Color base en material; el color del Image no se usa
                _image.color = Color.white;
            }

            Apply();
        }

        public void Apply()
        {
            if (_mat == null) return;
            _mat.SetColor("_Color", baseColor);
            _mat.SetFloat("_FillAlpha", Mathf.Clamp01(fillAlpha));
            _mat.SetFloat("_Thickness", Mathf.Clamp(thickness, 0f, 0.2f));
            _mat.SetFloat("_Radius", Mathf.Clamp01(cornerRadius));
            _mat.SetFloat("_Glow", Mathf.Max(0f, glow));
            _mat.SetFloat("_Dash", Mathf.Max(0f, dash));
            _mat.SetFloat("_DashSpeed", dashSpeed);
        }

        public void SetColor(Color c, float fillA = -1f)
        {
            baseColor = c;
            if (fillA >= 0f) fillAlpha = fillA;
            Apply();
        }

        private void OnValidate()
        {
            if (Application.isPlaying) Apply();
        }

        private void OnDestroy()
        {
            if (_mat != null)
            {
                Destroy(_mat);
            }
        }
    }
}

