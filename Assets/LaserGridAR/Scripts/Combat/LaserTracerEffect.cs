using UnityEngine;

namespace LaserGridAR.Combat
{
    /// <summary>
    /// Spawns colored 3D laser tracer beams, muzzle flash sparks, and explosive shockwaves.
    /// </summary>
    public class LaserTracerEffect : MonoBehaviour
    {
        private LineRenderer _line;
        private float _life;
        private float _maxLife;
        private Color _color;

        public static void Spawn(Vector3 start, Vector3 end, Color color, float duration = 0.14f, float width = 0.025f)
        {
            var go = new GameObject("LaserTracer");
            var fx = go.AddComponent<LaserTracerEffect>();
            fx.Init(start, end, color, duration, width);
            SpawnImpactBurst(end, color);
        }

        public static void SpawnImpactBurst(Vector3 pos, Color color)
        {
            var burst = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            burst.name = "ImpactSpark";
            burst.transform.position = pos;
            burst.transform.localScale = Vector3.one * 0.16f;
            Destroy(burst.GetComponent<Collider>());
            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = color;
            burst.GetComponent<Renderer>().material = mat;
            var shrink = burst.AddComponent<TransientScaleFade>();
            shrink.Duration = 0.18f;
        }

        public static void SpawnExplosionWave(Vector3 pos, float radius, Color color)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "BlastShockwave";
            sphere.transform.position = pos;
            sphere.transform.localScale = Vector3.one * 0.3f;
            Destroy(sphere.GetComponent<Collider>());
            var mat = new Material(Shader.Find("Sprites/Default"));
            color.a = 0.48f;
            mat.color = color;
            sphere.GetComponent<Renderer>().material = mat;
            var expand = sphere.AddComponent<TransientExpandFade>();
            expand.TargetDiameter = radius * 2f;
            expand.Duration = 0.35f;
        }

        private void Init(Vector3 start, Vector3 end, Color color, float duration, float width)
        {
            _color = color;
            _life = duration;
            _maxLife = duration;

            _line = gameObject.AddComponent<LineRenderer>();
            _line.positionCount = 2;
            _line.SetPosition(0, start);
            _line.SetPosition(1, end);
            _line.startWidth = width;
            _line.endWidth = width * 0.5f;
            _line.material = new Material(Shader.Find("Sprites/Default"));
            _line.startColor = Color.white;
            _line.endColor = color;
        }

        private void Update()
        {
            _life -= Time.deltaTime;
            if (_life <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            float a = Mathf.Clamp01(_life / _maxLife);
            Color c = _color;
            c.a = a;
            _line.startColor = new Color(1f, 1f, 1f, a);
            _line.endColor = c;
        }
    }

    public class TransientScaleFade : MonoBehaviour
    {
        public float Duration = 0.2f;
        private float _t;
        private Vector3 _initialScale;

        private void Start() => _initialScale = transform.localScale;

        private void Update()
        {
            _t += Time.deltaTime;
            float p = Mathf.Clamp01(_t / Duration);
            transform.localScale = Vector3.Lerp(_initialScale, Vector3.zero, p);
            if (p >= 1f) Destroy(gameObject);
        }
    }

    public class TransientExpandFade : MonoBehaviour
    {
        public float TargetDiameter = 5f;
        public float Duration = 0.35f;
        private float _t;
        private Renderer _r;

        private void Start() => _r = GetComponent<Renderer>();

        private void Update()
        {
            _t += Time.deltaTime;
            float p = Mathf.Clamp01(_t / Duration);
            float d = Mathf.Lerp(0.3f, TargetDiameter, p);
            transform.localScale = Vector3.one * d;
            if (_r != null)
            {
                Color c = _r.material.color;
                c.a = Mathf.Lerp(0.55f, 0f, p);
                _r.material.color = c;
            }
            if (p >= 1f) Destroy(gameObject);
        }
    }
}
