using UnityEngine;

/// <summary>
/// A thin bright ring that grows from its centre to a radius and fades out, then removes itself.
/// Used by TearBurstVfx to show how far Pip's Tear Burst reaches.
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class ShockwaveRing : MonoBehaviour
{
    private const int Segments = 64;

    private LineRenderer _line;
    private float _radius;
    private float _duration;
    private float _time;
    private Color _color;

    public void Init(float radius, float duration, Material material, Color color, int sortingOrder)
    {
        _radius = radius;
        _duration = Mathf.Max(0.05f, duration);
        _color = color;

        _line = GetComponent<LineRenderer>();
        _line.material = material;
        _line.useWorldSpace = false;
        _line.loop = true;
        _line.positionCount = Segments;
        _line.sortingOrder = sortingOrder;
        Draw(0f);
    }

    private void Update()
    {
        if (_line == null)
            return;
        _time += Time.deltaTime;
        float k = Mathf.Clamp01(_time / _duration);
        Draw(k);
        if (k >= 1f)
            Destroy(gameObject);
    }

    private void Draw(float k)
    {
        float eased = 1f - (1f - k) * (1f - k); // Fast out, slowing down.
        float r = Mathf.Lerp(0.3f, _radius, eased);
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            _line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
        }
        _line.widthMultiplier = Mathf.Lerp(0.45f, 0.05f, k);
        Color c = Color.Lerp(Color.white, _color, k);
        c.a = 1f - k * k;
        _line.startColor = _line.endColor = c;
    }
}
