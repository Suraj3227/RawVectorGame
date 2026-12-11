using UnityEngine;
public class namakhhh : MonoBehaviour
{
    public float minsize = 0.5f;
    public float maxsize = 2.0f;
    public float minspeed = 50f;
    public float maxspeed = 125f;
    public float spinmax = 10f;
    public bool tabahi = false;
    Rigidbody2D rb;
    void Start()
    {
        float randomsize = Random.Range(minsize,maxsize);
        transform.localScale = new Vector3(randomsize,randomsize,1);

        float randomspeed = Random.Range(minspeed,maxspeed)/randomsize;
        Vector2 randomdirection = Random.insideUnitCircle;

        rb = GetComponent<Rigidbody2D>();
        rb.AddForce(randomdirection*randomspeed);

        float randomtorque = Random.Range(-spinmax,spinmax);
        rb.AddTorque(randomtorque);
    }
    void Update()
    {
        if (tabahi)
        {
            tabahi = false;
        }
    }
    void OnCollisionEnter2D(Collision2D Collision)
    {
        tabahi = true;
    }
}
