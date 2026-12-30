using UnityEngine;

public class YardShake : MonoBehaviour
{
    Vector3 rest;
    float time;
    float tile = 1f;
    bool placed;

    public void Kick()
    {
        rest = transform.position;
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        placed = true;
        time = 0.16f;
    }

    void Capture()
    {
        if (placed) return;
        rest = transform.position;
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        placed = true;
    }

    void LateUpdate()
    {
        Capture();
        if (time <= 0f) return;
        time -= Time.deltaTime;
        float mag = Mathf.Max(0f, time / 0.16f) * tile * 0.08f;
        Vector2 kick = Random.insideUnitCircle * mag;
        transform.position = time > 0f ? rest + (Vector3)kick : rest;
    }
}
