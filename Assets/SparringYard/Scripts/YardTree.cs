using UnityEngine;

public class YardTree : MonoBehaviour
{
    int left = 3;
    float flash;
    SpriteRenderer body;

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
    }

    public void Chop()
    {
        if (left <= 0) return;
        left--;
        flash = 0.12f;
        if (left <= 0) Destroy(gameObject);
    }

    void Update()
    {
        if (body == null) return;
        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = new Color(1f, 0.72f, 0.55f, 1f);
        }
        else body.color = Color.white;
    }
}
