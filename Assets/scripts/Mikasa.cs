using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class Mikasa : MonoBehaviour
{
    public float aimTimeScale = 0.2f;
    public float maxWireLength = 15f;
    public float pullSpeed = 75f;
    public LayerMask obstLayer;
    public float WireWidth = 0.2f;

    public int maxCables = 4;

    [Header("Aim Guide Color")]
    public Color hitColor = new Color(1f,0.3f,1f, 0.1f);
    public Color missColor = new Color(1f,1f,1f,0.35f);

    private Camera mainCamera;
    private Rigidbody2D rb;
    private LineRenderer AimGuide;

    private class ActiveCables
    {
        public LineRenderer line;
        public Vector2 joint;
        public GameObject VisualObj;
        public float startlength;
        public bool grapple;
    }

    private List<ActiveCables> Cables =new List<ActiveCables>();
    private bool isAiming = false;
    private bool launchedThisFrame = false;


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
        SetAimGuideColour(missColor);

        defaultFixedDeltaTime = Time.fixedDeltaTime;
    }

    // Update is called once per frame
    void Update()
    {
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            StartAiming();
        }
        else if (isAiming && Mouse.current.leftButton.wasReleasedThisFrame)
        {
            StopAiming();
            ShootCable();
        }
        if (isAiming)
        {
            Vector3 mousepos = GetMousePos();
            if (Mouse.current.rightButton.wasPressedThisFrame | (mousepos-transform.position).magnitude < 0.2f)
            {
                StopAiming();
            }
            else 
            {
                // AimGuide.SetPosition(0, transform.position);
                // AimGuide.SetPosition(1, mousepos);  
                UpdateAimGuide();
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
        if (!launchedThisFrame && speeeeeed < 0.05f)
        {
            detachAll();
        }
    }
    void FixedUpdate()
    {
        launchedThisFrame = false;
        
        // if (Cables.Count > 0)
        // {
        //     foreach (var cable in Cables)
        //     {
        //         if (Vector2.Distance(transform.position, cable.joint) < 0.5f | Vector2.Distance(transform.position, cable.joint) > cable.startlength+0.1f)
        //         {
        //             TrimCable(cable);
        //         }
        //     }
        // }
        for (int i = Cables.Count - 1; i >= 0; i--)
        {
            ActiveCables cable = Cables[i];
            float dist = Vector2.Distance(transform.position, cable.joint);
            if (dist < 0.5f | dist > cable.startlength + 0.1f)
            {
                TrimCable(cable);
            }
        }
        if (Cables[0].grapple)
        {
            Vector2 rbPos = transform.position;
            Vector2 direction = (Cables[0].joint - rbPos).normalized;
            rb.linearVelocity = direction * pullSpeed*0.2f;
        }
    }
    private void StartAiming()
    {
        Time.timeScale = aimTimeScale;
        Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;

        isAiming = true;
        AimGuide.enabled = true;

    }
    private bool TryCastCable(out Vector2 origin, out Vector2 direction, out RaycastHit2D hit)
    {
        origin = transform.position;
        Vector2 mousepos = GetMousePos();
        Vector2 toMouse = mousepos - origin;

        if (toMouse.sqrMagnitude < 0.09f)
        {
            direction = Vector2.zero;
            hit = default;
            return false;
        }
        direction = toMouse.normalized;
        hit = Physics2D.Raycast(origin, direction, maxWireLength,obstLayer);
        return true;
    }
    private void UpdateAimGuide()
    {
        if (!TryCastCable(out Vector2 origin,out Vector2 direction, out RaycastHit2D hit))
        {
            AimGuide.SetPosition(0,transform.position);
            AimGuide.SetPosition(1,transform.position);
            SetAimGuideColour(missColor);
            return;
        }
        Vector2 mousepos = GetMousePos();
        bool hasHit = hit.collider != null;
        Vector2 end2D = hasHit ? hit.point : origin + direction*maxWireLength;
        if ((origin - mousepos).magnitude < maxWireLength)
        {
            AimGuide.SetPosition(0,origin);
            AimGuide.SetPosition(1,mousepos);
        }
        else 
        {
            AimGuide.SetPosition(0,origin);
            AimGuide.SetPosition(1,end2D);
        }
        SetAimGuideColour(hasHit ? hitColor : missColor);
    }
    private void StopAiming()
    {
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = defaultFixedDeltaTime;

        isAiming = false;
        AimGuide.enabled = false;
    }
    private void SetAimGuideColour(Color color)
    {
        AimGuide.startColor = color;
        AimGuide.endColor = color;
    }

    private void ShootCable()
    {
        if (!TryCastCable(out Vector2 thikana, out Vector2 _, out RaycastHit2D hit))
        {
            return;
        }
        // Vector2 thikana = transform.position;
        // Vector2 mousepos = GetMousePos();
        // Vector2 direction = (mousepos-thikana).normalized;
        // RaycastHit2D hit = Physics2D.Raycast(thikana, direction, maxWireLength, obstLayer);

        if(hit.collider != null)
        {
            Vector2 hookpoint = hit.point;
            Vector2 A = hookpoint-thikana;
            Vector2 B = Vector2.zero;
            if (Cables.Count > 1)
            {
                ActiveCables previousCable = Cables[Cables.Count - 1];
                B = previousCable.joint-thikana;
                previousCable.startlength = B.magnitude;
            }

            Vector2 theVect = A+B;
            rb.AddForce(theVect*pullSpeed);
            launchedThisFrame = true;

            if (Cables.Count >= maxCables)
            {
                TrimCable(Cables[0]);
            }

            float length = A.magnitude;
            ConnectCable(hookpoint,length);

            if (B.magnitude > 0f)
            {
                foreach ( var cable in Cables)
                {
                    cable.grapple = false;
                }
            }
        }
    }
    private Vector3 GetMousePos()
    {
        Vector3 mousepos = mainCamera.ScreenToWorldPoint(Mouse.current.position.value);
        mousepos.z = transform.position.z;
        return mousepos;
    }
    private void ConnectCable(Vector2 hookpoint,float length)
    {
        GameObject lineObj = new GameObject("Wire");
        lineObj.transform.SetParent(transform);

        foreach ( var cable in Cables)
        {
            cable.grapple = false;
        }

        LineRenderer newLine = lineObj.AddComponent<LineRenderer>();
        newLine.positionCount = 2;
        newLine.startWidth = WireWidth;
        newLine.endWidth = WireWidth;

        Cables.Add(new ActiveCables { joint = hookpoint,startlength = length, line = newLine, VisualObj = lineObj, grapple = true});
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

