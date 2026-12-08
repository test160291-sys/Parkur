using UnityEngine;


public class Player : MonoBehaviour
{
    [Tooltip("Mouse look sensitivity.")]
    public float speedRotate = 70f;
    public float speed;
    public Rigidbody Rigidbody;
    public float silaprigka;
    public Transform pointCamera;
    public Camera camera;
    public GameObject pointCamera2;
    public Animator animator;
    public int kolichestvoprigkov;
    [SerializeField, Min(0.1f)] private float flipDuration = 0.45f;

    private ParticleSystem jumpDust;
    private Material jumpDustMaterial;
    private Collider bodyCollider;
    private Vector2 movementInput;
    private float targetYaw;
    private float targetPitch;
    private float baseCameraElevation;
    private float yaw;
    private float pitch;
    private float cameraDistance;
    private float cameraDistanceVelocity;
    private float lastGroundContact = float.NegativeInfinity;
    private Quaternion modelHeading;
    private Vector3 modelRestPosition;
    private float flipProgress = 1f;

    private void Start()
    {
        bodyCollider = Rigidbody.GetComponent<Collider>();
        Rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        modelHeading = animator.transform.rotation;
        modelRestPosition = animator.transform.localPosition;

        Vector3 startingAngles = pointCamera.localEulerAngles;
        yaw = targetYaw = startingAngles.y;
        pitch = targetPitch = Mathf.DeltaAngle(0f, startingAngles.x);
        Vector3 cameraOffset = pointCamera.InverseTransformPoint(pointCamera2.transform.position);
        float horizontalDistance = new Vector2(cameraOffset.x, cameraOffset.z).magnitude;
        baseCameraElevation = Mathf.Atan2(cameraOffset.y, horizontalDistance) * Mathf.Rad2Deg;
        cameraDistance = Vector3.Distance(pointCamera.position, pointCamera2.transform.position);
        Shader shader = Resources.Load<Shader>("JumpDust");
        if (shader == null)
            return;

        GameObject dust = new GameObject("Jump Dust");
        dust.SetActive(false);
        dust.transform.SetParent(transform, false);
        jumpDust = dust.AddComponent<ParticleSystem>();

        var main = jumpDust.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.52f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.31f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 64;
        var emission = jumpDust.emission;
        emission.enabled = false;
        var shape = jumpDust.shape;
        shape.enabled = false;

        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.5f, 0.4f), new GradientAlphaKey(0f, 1f) });
        var color = jumpDust.colorOverLifetime;
        color.enabled = true;
        color.color = fade;

        var size = jumpDust.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1.6f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1f));

        jumpDustMaterial = new Material(shader);
        var renderer = dust.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = jumpDustMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        dust.SetActive(true);
    }

    private void EmitJumpDust()
    {
        if (jumpDust == null)
            return;

        Vector3 feet = transform.position;
        if (bodyCollider != null)
        {
            feet = bodyCollider.bounds.center;
            feet.y = bodyCollider.bounds.min.y;
        }
        feet.y += 0.08f;

        jumpDust.Play();
        for (int i = 0; i < 13; i++)
        {
            Vector2 spread = Random.insideUnitCircle;
            Vector3 direction = new Vector3(spread.x, 0f, spread.y);
            var particle = new ParticleSystem.EmitParams
            {
                position = feet + direction * 0.18f,
                velocity = direction * Random.Range(0.75f, 1.3f) + Vector3.up * Random.Range(0.12f, 0.45f)
            };
            jumpDust.Emit(particle, 1);
        }
    }

    private void OnDestroy()
    {
        if (jumpDustMaterial != null)
            Destroy(jumpDustMaterial);
    }

    private void Update()
    {
        movementInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        // Mouse axes already report the movement accumulated during this frame.
        float sensitivity = speedRotate * 0.05f;
        targetYaw = Mathf.Repeat(targetYaw + Input.GetAxisRaw("Mouse X") * sensitivity, 360f);
        targetPitch = Mathf.Clamp(targetPitch - Input.GetAxisRaw("Mouse Y") * sensitivity,
            -24f - baseCameraElevation, 78f - baseCameraElevation);

        if (Input.GetKeyDown(KeyCode.Space))
            Jump();

        animator.SetFloat("speed", Mathf.Abs(movementInput.x) + Mathf.Abs(movementInput.y));
    }

    private void Jump()
    {
        bool groundJump = kolichestvoprigkov == 2 &&
            (Time.fixedTime - lastGroundContact <= Time.fixedDeltaTime * 1.5f || HasGroundUnderFeet());
        bool secondJump = kolichestvoprigkov == 1;
        if ((!groundJump && !secondJump) || silaprigka <= 0f)
            return;

        if (secondJump)
        {
            Vector3 velocity = Rigidbody.linearVelocity;
            velocity.y = 0f;
            Rigidbody.linearVelocity = velocity;
            flipProgress = 0f;
        }

        Rigidbody.AddForce(0f, silaprigka * 3f, 0f, ForceMode.Impulse);
        EmitJumpDust();
        kolichestvoprigkov--;
    }

    private bool HasGroundUnderFeet()
    {
        if (bodyCollider == null || !Rigidbody.IsSleeping())
            return false;

        Bounds bounds = bodyCollider.bounds;
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.z, bounds.extents.y) * 0.85f;
        Vector3 origin = bounds.center;
        origin.y = bounds.min.y + radius + 0.06f;
        return Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, 0.14f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f;
    }

    private Quaternion MovementHeading => transform.rotation * Quaternion.Euler(0f, yaw, 0f);

    private void FixedUpdate()
    {
        Vector3 direction = MovementHeading * new Vector3(movementInput.x, 0f, movementInput.y);
        Rigidbody.linearVelocity = direction * speed + Vector3.up * Rigidbody.linearVelocity.y;
    }

    private void LateUpdate()
    {
        float lookBlend = 1f - Mathf.Exp(-22f * Time.deltaTime);
        yaw = Mathf.LerpAngle(yaw, targetYaw, lookBlend);
        pitch = Mathf.Lerp(pitch, targetPitch, lookBlend);
        pointCamera.localRotation = Quaternion.Euler(pitch, yaw, 0f);

        Vector3 movement = MovementHeading * new Vector3(movementInput.x, 0f, movementInput.y);
        if (movement.sqrMagnitude > 0.001f)
        {
            Quaternion facing = Quaternion.LookRotation(movement);
            float turnBlend = 1f - Mathf.Exp(-15f * Time.deltaTime);
            modelHeading = Quaternion.Slerp(modelHeading, facing, turnBlend);
        }
        UpdateModelPose();

        Vector3 pivot = pointCamera.position;
        Vector3 offset = pointCamera2.transform.position - pivot;
        float desiredDistance = offset.magnitude;
        if (desiredDistance < 0.001f)
            return;

        Vector3 direction = offset / desiredDistance;
        if (Physics.Raycast(pivot, direction, out RaycastHit hit, desiredDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            desiredDistance = Mathf.Max(0.05f, hit.distance - 0.12f);

        // Pull in immediately at an obstacle, then ease back out when the view clears.
        if (desiredDistance < cameraDistance)
        {
            cameraDistance = desiredDistance;
            cameraDistanceVelocity = 0f;
        }
        else
        {
            cameraDistance = Mathf.SmoothDamp(cameraDistance, desiredDistance, ref cameraDistanceVelocity, 0.12f);
        }

        camera.transform.SetPositionAndRotation(pivot + direction * cameraDistance, Quaternion.LookRotation(-direction));
    }

    private void UpdateModelPose()
    {
        Transform model = animator.transform;
        if (flipProgress >= 1f)
        {
            model.localPosition = modelRestPosition;
            model.rotation = modelHeading;
            return;
        }

        flipProgress = Mathf.MoveTowards(flipProgress, 1f, Time.deltaTime / flipDuration);
        float angle = 360f * Mathf.SmoothStep(0f, 1f, flipProgress);
        Quaternion flip = Quaternion.AngleAxis(angle, Vector3.right);
        Vector3 restPosition = model.parent.TransformPoint(modelRestPosition);
        Vector3 center = restPosition;
        if (bodyCollider != null)
            center.y = bodyCollider.bounds.center.y;

        Vector3 offset = Quaternion.Inverse(modelHeading) * (restPosition - center);
        model.SetPositionAndRotation(center + modelHeading * (flip * offset), modelHeading * flip);
    }

    private void OnCollisionEnter(Collision collision) => CheckGroundContact(collision);

    private void OnCollisionStay(Collision collision) => CheckGroundContact(collision);

    private void CheckGroundContact(Collision collision)
    {
        if (Rigidbody.linearVelocity.y > 0.1f)
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y <= 0.5f)
                continue;

            lastGroundContact = Time.fixedTime;
            kolichestvoprigkov = 2;
            flipProgress = 1f;
            break;
        }
    }
}
