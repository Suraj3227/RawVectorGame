using UnityEngine;
using UnityEngine.InputSystem;

public class spiderman : MonoBehaviour
{
    public float aimTimeScale = 0.2f;
    public float maxWireLength = 15f;
    public float pullSpeed = 55f;
    public LayerMask obstLayer;
    public float WireWidth = 0.2f;

    private Camera mainCamera;
    private Rigidbody2D rb;
    private LineRenderer lineRenderer;

    private Vector3 hookpoint;
    private bool pointing = false;
    private bool isSwinging = false;
    private float startlength;

    private float defaultFixedDeltaTime;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        mainCamera = Camera.main;
        rb = GetComponent<Rigidbody2D>();
        lineRenderer = GetComponent<LineRenderer>();

        lineRenderer.enabled = false;
        lineRenderer.positionCount = 2;
        lineRenderer.startWidth = WireWidth;
        lineRenderer.endWidth = WireWidth;

        defaultFixedDeltaTime = Time.fixedDeltaTime;
    }

    // Update is called once per frame
    void Update()
    {
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            StartAiming();
        }
        else if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            ShootWire();
        }
        if (pointing)
        {
            if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                StopSwinging();
            }
            if (!isSwinging)
            {
                Vector3 mousepos = mainCamera.ScreenToWorldPoint(Mouse.current.position.value);
                hookpoint = mousepos;
                lineRenderer.SetPosition(0, transform.position);
                lineRenderer.SetPosition(1, hookpoint);                
            }
            else
            {
                lineRenderer.SetPosition(0, transform.position);
                lineRenderer.SetPosition(1, hookpoint);
            }
        }
    }
    void FixedUpdate()
    {
        if (pointing)
        {
            if (Vector2.Distance(transform.position, hookpoint) < 0.5f)
            {
                StopSwinging();
            }
            if (isSwinging)
            {
                if (Vector2.Distance(transform.position, hookpoint) > startlength)
                {
                    StopSwinging();
                }
            }
        }
    }
    private void StartAiming()
    {
        Time.timeScale = aimTimeScale;
        Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;

        pointing = true;
        lineRenderer.enabled = true;

    }
    private void ShootWire()
    {
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = defaultFixedDeltaTime;

        Vector3 mousepos = mainCamera.ScreenToWorldPoint(Mouse.current.position.value);
        Vector2 direction = (mousepos-transform.position).normalized;
        RaycastHit2D hit = Physics2D.Raycast(transform.position, direction, maxWireLength, obstLayer);

        if(hit.collider != null)
        {
            hookpoint = hit.point;
            isSwinging = true;
            Vector2 theVect = hookpoint - transform.position;
            startlength = (hookpoint - transform.position).magnitude;
            rb.AddForce(theVect*pullSpeed);
        }
        else
        {
            StopSwinging();
        }
    }

    private void StopSwinging()
    {
        isSwinging = false;
        lineRenderer.enabled = false;
        pointing = false;
    }
    void OnCollisionEnter2D(Collision2D Collision)
    {
        if (isSwinging)
        {
            StopSwinging();
        }
    }
}
