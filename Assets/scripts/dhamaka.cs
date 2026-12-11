using UnityEngine;

public class dhamaka : MonoBehaviour
{
    private namakhhh batasaale;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    { 

    }

    // Update is called once per frame
    void Update()
    {

    }
    void OnCollisionEnter2D(Collision2D Collision)
    {
        namakhhh batasaale = Collision.gameObject.GetComponent<namakhhh>();
        if (batasaale != null && batasaale.tabahi)
        {
            Destroy(gameObject);
        }
    }
}
