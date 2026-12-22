using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class Mikasa : EquipmentBase
{
    public bool detachCablesOnUnequip = false;


    public float aimTimeScale = 0.2f;
    public float maxWireLength = 15f;
    public float pullSpeed = 75f;
    public LayerMask obstLayer;
    public float WireWidth = 0.2f;

    public int maxCables = 4;

    [Header("Aim Guide Color")]
    public Color hitColor = new Color(1f,0.3f,1f, 0.1f);
    public Color missColor = new Color(1f,1f,1f,0.35f);

    [Header("Wire Wave Animation")]
    public int wireSegments = 20;
    public float waveDuration = 0.35f;
    public float waveAmplitudeRatio = 0.08f;
    public float maxWaveAmplitude = 1.0f;
    public float waveCycles = 1.5f;
    public float waveSpeed = 30f;
    public float waveDamping = 3.5f;

    // private Camera mainCamera;
    // private Rigidbody2D rb;
    private LineRenderer AimGuide;

    private class ActiveCables
    {
        public LineRenderer line;
        public Vector2 joint;
        public GameObject VisualObj;
        public float startlength;
        public bool grapple;
        public float age;
    }

    private List<ActiveCables> Cables =new List<ActiveCables>();
    private bool isAiming = false;
    private bool launchedThisFrame = false;


    private float defaultFixedDeltaTime;

    // void Start()
    // {
    //     mainCamera = Camera.main;
    //     rb = GetComponent<Rigidbody2D>();
    //     AimGuide = GetComponent<LineRenderer>();

    //     AimGuide.enabled = false;
    //     AimGuide.positionCount = 2;
    //     AimGuide.startWidth = WireWidth;
    //     AimGuide.endWidth = WireWidth;
    //     SetAimGuideColor(missColor);

    //     defaultFixedDeltaTime = Time.fixedDeltaTime;
    // }
    void Awake()
    {
        type = EquipmentType.Mobility;

        AimGuide = GetComponent<LineRenderer>();
        AimGuide.enabled = false;
        AimGuide.positionCount = 2;
        AimGuide.startWidth = WireWidth;
        AimGuide.endWidth = WireWidth;
        SetAimGuideColor(missColor);

        defaultFixedDeltaTime = Time.fixedDeltaTime;
    }

    public override void OnUnequip()
    {
        base.OnUnequip();

        // Prevents getting trapped in aimTimeScale if the player swaps slots mid-aim
        if (isAiming) StopAiming();

        if (detachCablesOnUnequip) detachAll();
    }

    public override void OnPrimaryDown()
    {
        StartAiming();
    }

    public override void OnPrimaryUp()
    {
        if (!isAiming) return;
        StopAiming();
        ShootCable();
    }

    public override void OnSecondaryDown()
    {
        if (isAiming) StopAiming();
    }

    void Update()
    {
        // if (Mouse.current.leftButton.wasPressedThisFrame)
        // {
        //     StartAiming();
        // }
        // else if (isAiming && Mouse.current.leftButton.wasReleasedThisFrame)
        // {
        //     StopAiming();
        //     ShootCable();
        // }
        if (isEquipped && isAiming)
        {
            Vector3 mousepos = GetMousePos();
            if (Mouse.current.rightButton.wasPressedThisFrame | (mousepos-transform.position).magnitude < 0.2f)
            {
                StopAiming();
            }
            else 
            { 
                UpdateAimGuide();
            }
        }
        if (Cables.Count > 0)
        {
            foreach (var cable in Cables)
            {
                cable.age += Time.deltaTime;
                UpdateCableWave(cable);
            }
        }
        float speeeeeed = playerRb.linearVelocity.magnitude;
        if (!launchedThisFrame && speeeeeed < 0.05f)
        {
            detachAll();
        }
    }
    void FixedUpdate()
    {
        launchedThisFrame = false;

        for (int i = Cables.Count - 1; i >= 0; i--)
        {
            ActiveCables cable = Cables[i];
            float dist = Vector2.Distance(transform.position, cable.joint);
            if (dist < 0.5f | dist > cable.startlength + 0.5f)
            {
                TrimCable(cable);
            }
        }
        if (Cables.Count == 1 && Cables[0].grapple)
        {
            Vector2 rbPos = transform.position;
            Vector2 direction = (Cables[0].joint - rbPos).normalized;
            playerRb.linearVelocity = direction * pullSpeed*0.2f;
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
            SetAimGuideColor(missColor);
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
        SetAimGuideColor(hasHit ? hitColor : missColor);
    }
    private void StopAiming()
    {
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = defaultFixedDeltaTime;

        isAiming = false;
        AimGuide.enabled = false;
    }
    private void SetAimGuideColor(Color color)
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
            playerRb.AddForce(theVect*pullSpeed);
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

    private void UpdateCableWave(ActiveCables cable)
    {
        Vector3 start = transform.position;
        Vector3 end = new Vector3(cable.joint.x, cable.joint.y, start.z);

        if (waveDuration <= 0f || cable.age >= waveDuration)
        {
            if (cable.line.positionCount != 2)
            {
                cable.line.positionCount = 2;
            }
            cable.line.SetPosition(0, start);
            cable.line.SetPosition(1, end);
            return;
        }

        Vector2 start2D = start;
        Vector2 delta = cable.joint - start2D;
        float currentLength = delta.magnitude;

        if (currentLength < 0.0001f)
        {
            if (cable.line.positionCount != 2)
            {
                cable.line.positionCount = 2;
            }
            cable.line.SetPosition(0, start);
            cable.line.SetPosition(1, end);
            return;
        }

        int segments = Mathf.Max(2, wireSegments);
        if (cable.line.positionCount != segments)
        {
            cable.line.positionCount = segments;
        }

        Vector2 perp = new Vector2(-delta.y / currentLength, delta.x / currentLength);
        float normAge = Mathf.Clamp01(cable.age / waveDuration);
        float decay = Mathf.Exp(-waveDamping * normAge) * (1f - normAge);
        float amplitude = Mathf.Min(cable.startlength * waveAmplitudeRatio, maxWaveAmplitude) * decay;

        for (int i = 0; i < segments; i++)
        {
            float t = (float)i / (segments - 1);
            float envelope = Mathf.Sin(t * Mathf.PI);
            float wave = Mathf.Sin(t * Mathf.PI * 2f * waveCycles - cable.age * waveSpeed);
            Vector2 point = start2D + delta * t + perp * (envelope * wave * amplitude);
            cable.line.SetPosition(i, new Vector3(point.x, point.y, start.z));
        }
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

