using TMPro;
using UnityEngine;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Wspólny system wyskakujących pływających liczb obrażeń (Damage Numbers / Damage Ticks)
    /// używany przez strzały gracza, celne trafienia, pułapki oraz efekty statusowe i synergie.
    /// </summary>
    public class DamageNumberPopup : MonoBehaviour
    {
        private TextMeshPro _textMesh;
        private float _lifetime = 0.65f;
        private float _elapsed;
        private Vector3 _velocity;
        private Color _startColor;

        public static void Spawn(Vector3 worldPosition, float damageAmount, Color color, float scale = 1f)
        {
            if (damageAmount <= 0f)
                return;

            SpawnLabel(worldPosition, Mathf.RoundToInt(damageAmount).ToString(), color, scale);
        }

        public static void SpawnLabel(Vector3 worldPosition, string label, Color color, float scale = 1f)
        {
            if (string.IsNullOrEmpty(label))
                return;

            GameObject go = new GameObject("DamageNumberPopup");
            Vector3 jitter = new Vector3(
                Random.Range(-0.22f, 0.22f),
                Random.Range(0.05f, 0.25f),
                Random.Range(-0.22f, 0.22f)
            );
            go.transform.position = worldPosition + jitter;

            DamageNumberPopup popup = go.AddComponent<DamageNumberPopup>();
            popup.Initialize(label, color, scale);
        }

        private void Initialize(string label, Color color, float scale)
        {
            _startColor = color;
            _velocity = new Vector3(Random.Range(-0.3f, 0.3f), 1.35f, Random.Range(-0.3f, 0.3f));

            _textMesh = gameObject.AddComponent<TextMeshPro>();
            _textMesh.text = label;
            _textMesh.fontSize = 4.5f;
            _textMesh.fontStyle = FontStyles.Bold;
            _textMesh.alignment = TextAlignmentOptions.Center;
            _textMesh.color = color;
            _textMesh.textWrappingMode = TextWrappingModes.NoWrap;
            _textMesh.sortingOrder = 50;

            transform.localScale = Vector3.one * (0.85f * Mathf.Clamp(scale, 0.6f, 2f));
        }

        private void LateUpdate()
        {
            _elapsed += Time.deltaTime;
            if (_elapsed >= _lifetime)
            {
                Destroy(gameObject);
                return;
            }

            transform.position += _velocity * Time.deltaTime;
            _velocity = Vector3.Lerp(_velocity, Vector3.up * 0.35f, Time.deltaTime * 4f);

            Camera cam = Camera.main;
            if (cam != null)
            {
                transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
            }

            float t = _elapsed / _lifetime;
            float alpha = t < 0.45f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.45f) / 0.55f);
            if (_textMesh != null)
            {
                Color c = _startColor;
                c.a = alpha;
                _textMesh.color = c;
            }
        }
    }
}
