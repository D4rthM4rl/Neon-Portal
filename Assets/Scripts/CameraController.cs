using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

public class CameraController : MonoBehaviour
{
    public static CameraController instance;

    /// <summary>The player GameObject the camera should follow.</summary>
    private GameObject player;
    /// <summary>
    /// The currently active Cinemachine virtual camera. Typed as the concrete (deprecated but
    /// still functional) CinemachineVirtualCamera rather than ICinemachineCamera, because CM3's
    /// ICinemachineCamera interface no longer exposes Follow, State, or the owning GameObject -
    /// those live on the concrete camera classes now.
    /// </summary>
    [System.NonSerialized] public CinemachineVirtualCamera virtualCamera;
    /// <summary>The Cinemachine Brain which drives the main camera.</summary>
    [System.NonSerialized] private CinemachineBrain brain;
    /// <summary>
    /// The speed at which the camera rotates to match the player's gravity direction
    /// in degrees per second.
    /// </summary>
    public float cameraRotateSpeed = 360f;

    private Coroutine returnToPlayerCoroutine;
    private float savedConfinerDamping;
    private float savedXDamping;
    private float savedYDamping;
    private float savedZDamping;
    private bool hasSavedDamping;

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        brain = GetComponent<CinemachineBrain>();
        if (brain == null)
        {
            Debug.LogError("CinemachineBrain component not found on the camera.");
            return;
        }
        brain.IgnoreTimeScale = true;
        StartCoroutine(GetCamera(brain));
    }

    /// <summary>
    /// Sets the virtual camera to follow the player once the player and camera are available.
    /// </summary>
    /// <param name="brain">The Cinemachine Brain which controls the camera.</param>
    private IEnumerator GetCamera(CinemachineBrain brain)
    {
        player = Player.instance.gameObject;

        if (player == null)
        {
            Debug.LogError("Player GameObject with tag 'Player' not found.");
            yield break;
        }

        // Wait until the active virtual camera is available.
        while (brain.ActiveVirtualCamera == null)
        {
            yield return null;
        }

        // ActiveVirtualCamera comes back as the slimmed-down ICinemachineCamera interface in CM3,
        // so cast down to the concrete type this rig actually uses. If you ran Cinemachine's scene
        // upgrade tool and this camera is now a CinemachineCamera instead, this cast will return
        // null and you'll want to rework this script around the new component pipeline instead.
        virtualCamera = brain.ActiveVirtualCamera as CinemachineVirtualCamera;
        if (virtualCamera == null)
        {
            Debug.LogError("Active Cinemachine camera is not a CinemachineVirtualCamera.");
            yield break;
        }

        if (!virtualCamera.Follow) virtualCamera.Follow = player.transform;

        float targetAspect = 16f / 9f; // your original design aspect
        float windowAspect = (float)Screen.width / (float)Screen.height;
        float scaleHeight = windowAspect / targetAspect;

        if (scaleHeight > 1.0f)
        {
            virtualCamera.m_Lens.OrthographicSize /= scaleHeight;
        }
    }

    void Update()
    {
        if (player != null && virtualCamera != null && Settings.instance != null && Settings.instance.rotateCameraWithGravity)
        {
            Transform virtualCameraTransform = virtualCamera.transform;
            Vector2 grav = player.GetComponent<Player>().gravityDirection.normalized;
            float targetAngle = Vector2.SignedAngle(Vector2.down, grav);

            Quaternion targetRotation = Quaternion.Euler(0f, 0f, targetAngle);

            virtualCameraTransform.rotation = Quaternion.RotateTowards(
                virtualCameraTransform.rotation,
                targetRotation,
                cameraRotateSpeed * Time.unscaledDeltaTime
            );
            // Quaternion backgroundRotation = Quaternion.Euler(0f, 0f, -targetAngle);
            // bg.transform.rotation = backgroundRotation;
        }
    }

    /// <summary>
    /// Smoothly returns the camera to the player after a death or reset while gameplay time is paused.
    /// </summary>
    /// <param name="duration">How long the return animation should take in real time.</param>
    public void BeginReturnToPlayer(float duration = 0.5f)
    {
        if (returnToPlayerCoroutine != null)
        {
            StopCoroutine(returnToPlayerCoroutine);
            RestoreFollowDamping();
        }
        returnToPlayerCoroutine = StartCoroutine(ReturnToPlayerRoutine(duration));
    }

    private IEnumerator ReturnToPlayerRoutine(float duration)
    {
        SetFollowDamping(0f);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (brain != null)
                brain.ManualUpdate();
            yield return null;
        }

        RestoreFollowDamping();
        returnToPlayerCoroutine = null;
    }

    private void SetFollowDamping(float damping)
    {
        if (virtualCamera == null)
            return;

        CinemachineConfiner2D confiner = virtualCamera.GetComponent<CinemachineConfiner2D>();
        if (confiner != null)
        {
            if (!hasSavedDamping)
                savedConfinerDamping = confiner.Damping;
            confiner.Damping = damping;
        }

        CinemachineFramingTransposer transposer =
            virtualCamera.GetCinemachineComponent<CinemachineFramingTransposer>();
        if (transposer != null)
        {
            if (!hasSavedDamping)
            {
                savedXDamping = transposer.m_XDamping;
                savedYDamping = transposer.m_YDamping;
                savedZDamping = transposer.m_ZDamping;
                hasSavedDamping = true;
            }
            transposer.m_XDamping = damping;
            transposer.m_YDamping = damping;
            transposer.m_ZDamping = damping;
        }
    }

    private void RestoreFollowDamping()
    {
        if (virtualCamera == null)
            return;

        CinemachineConfiner2D confiner = virtualCamera.GetComponent<CinemachineConfiner2D>();
        if (confiner != null)
            confiner.Damping = savedConfinerDamping;

        CinemachineFramingTransposer transposer =
            virtualCamera.GetCinemachineComponent<CinemachineFramingTransposer>();
        if (transposer != null)
        {
            transposer.m_XDamping = savedXDamping;
            transposer.m_YDamping = savedYDamping;
            transposer.m_ZDamping = savedZDamping;
        }

        hasSavedDamping = false;
    }
}