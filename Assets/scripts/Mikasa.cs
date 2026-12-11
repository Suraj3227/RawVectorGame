using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class Mikasa : MonoBehaviour
{
    public float aimTimeScale = 0.2f;
    public float maxWireLength = 15f;
    public float pullSpeed = 55f;
    public LayerMask obstLayer;
    public float WireWidth = 0.2f;

    public int maxCables = 3;

    private Camera mainCamera;
    private Rigidbody2D rb;
    private LineRenderer AimGuide;

    private class ActiveCables
    {
        public LineRenderer line;
        public Vector2 joint;
        public GameObject VisualObj;
        public float startlength;
    }

    private List<ActiveCables> Cables =new List<ActiveCables>();
    private bool isAiming = false;


    private float defaultFixedDeltaTime;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        mainCamera = Camera.main;
        rb = GetComponent<Rigidbody2D>();
        AimGuide = GetComponent<LineRenderer>();

        AimGuide.enabled = false;
        AimGuide.positionCount = 2;
        AimGuide.startWidth = WireWidth;
        AimGuide.endWidth = WireWidth;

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
            isAiming = false;
            AimGuide.enabled = false;
            ShootCable();
        }
        if (isAiming)
        {
            if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                isAiming = false;
                AimGuide.enabled = false;
            }
            else 
            {
                Vector3 mousepos = mainCamera.ScreenToWorldPoint(Mouse.current.position.value);
                AimGuide.SetPosition(0, transform.position);
                AimGuide.SetPosition(1, mousepos);  
            }
        }
        if (Cables.Count > 0)
        {
            foreach (var cable in Cables)
            {
                cable.line.SetPosition(0,transform.position);
                cable.line.SetPosition(1,cable.joint);
            }
        }
        float speeeeeed = rb.linearVelocity.magnitude;
        if (speeeeeed == 0f)
        {
            detachAll();
        }

    }
    void FixedUpdate()
    {
        if (Cables.Count > 0)
        {
            foreach (var cable in Cables)
            {
                if (Vector2.Distance(transform.position, cable.joint) < 0.5f | Vector2.Distance(transform.position, cable.joint) > cable.startlength)
                {
                    TrimCable(cable);
                }
            }
        }
    }
    private void StartAiming()
    {
        Time.timeScale = aimTimeScale;
        Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;

        isAiming = true;
        AimGuide.enabled = true;

    }
    private void ShootCable()
    {
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = defaultFixedDeltaTime;

        Vector2 thikana = transform.position;
        Vector3 mousepos = mainCamera.ScreenToWorldPoint(Mouse.current.position.value);
        Vector2 direction = (mousepos-transform.position).normalized;
        RaycastHit2D hit = Physics2D.Raycast(transform.position, direction, maxWireLength, obstLayer);

        if(hit.collider != null)
        {
            Vector2 hookpoint = hit.point;
            Vector2 A = hookpoint-thikana;
            Vector2 B = new Vector2(0f,0f);
            if (Cables.Count > 0)
            {
                ActiveCables previousCable = Cables[Cables.Count - 1];
                B = previousCable.joint-thikana;
                previousCable.startlength = B.magnitude;
            }

            Vector2 theVect = A+B;
            rb.AddForce(theVect*pullSpeed);
            if (Cables.Count >= maxCables)
            {
                TrimCable(Cables[0]);
            }

            float length = (hookpoint - thikana).magnitude;
            ConnectCable(hit.point,length);
        }
    }

    private void ConnectCable(Vector2 hookpoint,float length)
    {
        GameObject lineObj = new GameObject("Wire");
        lineObj.transform.SetParent(transform);

        LineRenderer newLine = lineObj.AddComponent<LineRenderer>();
        newLine.positionCount = 2;
        newLine.startWidth = WireWidth;
        newLine.endWidth = WireWidth;

        Cables.Add(new ActiveCables { joint = hookpoint,startlength = length, line = newLine, VisualObj = lineObj});
    }
    private void TrimCable(ActiveCables targetcable)
    {
        if(Cables.Contains(targetcable))
        {
            Destroy(targetcable.VisualObj);
            Cables.Remove(targetcable);
        }
    }
    private void detachAll()
    {
        foreach (var ahh in Cables)
        {
            Destroy(ahh.VisualObj);
        }
        Cables.Clear();
    }

}

