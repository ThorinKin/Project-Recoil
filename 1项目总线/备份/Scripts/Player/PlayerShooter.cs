// Assets/Scripts/Player/PlayerShooter.cs
// 总注释：挂玩家预制体。玩家射击控制；读取 FireHeld，按射速进行 hitscan 开火；命中敌人扣血，命中墙体发事件；播放枪焰、武器后坐与曳光弹表现，并接入射击 / 墙体命中音效。

using LiangWu.GameFeel;
using UnityEngine;

public sealed class PlayerShooter : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private PlayerAimController aimController;
    [SerializeField] private Transform muzzle;
    [SerializeField] private WeaponKickPresenter weaponKickPresenter;
    [SerializeField] private ParticleSystem[] muzzleFlashSystems;

    [Header("Weapon")]
    [SerializeField] private float fireRate = 8.5f;
    [SerializeField] private int bulletDamage = 1;
    [SerializeField] private float fireRange = 40f;
    [SerializeField] private float startForwardOffset = 0.05f;
    [SerializeField] private float spreadAngle = 0f;
    [SerializeField] private LayerMask hitMask = ~0;

    [Header("Tracer")]
    [SerializeField] private GameObject tracerPrefab;
    [SerializeField] private float tracerLifeTime = 0.07f;
    [SerializeField] private float tracerStartOffset = 0.02f;
    [SerializeField] private bool spawnTracerOnMiss = true;
    [SerializeField, Range(0.3f, 1f)] private float tracerLengthScale = 0.82f;
    [SerializeField] private float tracerForwardBias = 0.12f;
    [SerializeField] private float minAimDistanceFromMuzzle = 0.65f;
    [SerializeField, Range(-1f, 1f)] private float minFireForwardDot = 0.15f;

    [Header("Optional VFX")]
    [SerializeField] private GameObject hitEnemyVfxPrefab;
    [SerializeField] private GameObject hitWallVfxPrefab;
    [SerializeField] private float hitVfxLifeTime = 1.5f;

    [Header("Sfx")]
    [SerializeField] private AudioClip[] shootClips;
    [SerializeField] private float shootSfxVolume = 0.92f;
    [SerializeField] private AudioClip[] hitWallClips;
    [SerializeField] private float hitWallSfxVolume = 0.90f;
    [SerializeField, Range(0f, 1f)] private float hitWallSpatialBlend = 0.92f;
    [SerializeField] private float hitWallMinDistance = 2f;
    [SerializeField] private float hitWallMaxDistance = 22f;

    [Header("Debug")]
    [SerializeField] private bool autoFindRefs = true;
    [SerializeField] private bool autoFindMuzzleFlashSystems = true;
    [SerializeField] private bool autoFindVfxRoot = true;
    [SerializeField] private bool drawDebugShot = false;

    private float _nextFireTime;
    private Transform _vfxRoot;

    private void Awake()
    {
        if (autoFindRefs)
        {
            if (inputReader == null)
            {
                inputReader = GetComponent<PlayerInputReader>();
            }

            if (aimController == null)
            {
                aimController = GetComponent<PlayerAimController>();
            }

            if (weaponKickPresenter == null)
            {
                weaponKickPresenter = GetComponentInChildren<WeaponKickPresenter>(true);
            }
        }

        if (muzzle == null)
        {
            Transform found = transform.Find("VisualRoot/GunPivot/Muzzle");
            if (found != null)
            {
                muzzle = found;
            }
        }

        if (autoFindMuzzleFlashSystems && (muzzleFlashSystems == null || muzzleFlashSystems.Length == 0) && muzzle != null)
        {
            muzzleFlashSystems = muzzle.GetComponentsInChildren<ParticleSystem>(true);
        }

        if (autoFindVfxRoot && GameManager.Instance != null && GameManager.Instance.Refs != null)
        {
            _vfxRoot = GameManager.Instance.Refs.vfxRoot;
        }
    }

    private void Update()
    {
        if (inputReader == null || aimController == null || muzzle == null)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.FlowState.InRun)
        {
            return;
        }

        if (!inputReader.FireHeld)
        {
            return;
        }

        if (Time.time < _nextFireTime)
        {
            return;
        }

        FireOnce();
        _nextFireTime = Time.time + (1f / Mathf.Max(0.01f, fireRate));
    }

    private void FireOnce()
    {
        Vector3 muzzlePos = muzzle.position;
        Vector3 fireDir = ResolveFireDirection(muzzlePos);
        Vector3 rayOrigin = muzzlePos + fireDir * startForwardOffset;

        PlayMuzzleFlash();
        weaponKickPresenter?.PlayFireKick(1f);
        PlayShootAudio();

        GameSignals.OnWeaponFired?.Invoke(muzzlePos, fireDir);

        if (Physics.Raycast(rayOrigin, fireDir, out RaycastHit hit, fireRange, hitMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 tracerStart = muzzlePos + fireDir * tracerStartOffset;
            Vector3 tracerEnd = hit.point;
            SpawnTracer(tracerStart, tracerEnd);

            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();

            if (damageable != null)
            {
                DamageInfo damage = new DamageInfo
                {
                    amount = bulletDamage,
                    hitPoint = hit.point,
                    hitDir = fireDir,
                    sourceType = DamageSourceType.Bullet,
                    sourceObject = gameObject
                };

                damageable.ApplyDamage(damage);
                SpawnOneShotVfx(hitEnemyVfxPrefab, hit.point, Quaternion.LookRotation(hit.normal));
            }
            else
            {
                GameSignals.OnBulletHitWall?.Invoke(hit.point, hit.normal);
                SpawnOneShotVfx(hitWallVfxPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                PlayHitWallAudio(hit.point);
            }

            if (drawDebugShot)
            {
                Debug.DrawLine(rayOrigin, hit.point, Color.red, 0.1f);
            }
        }
        else
        {
            if (spawnTracerOnMiss)
            {
                Vector3 tracerStart = muzzlePos + fireDir * tracerStartOffset;
                Vector3 tracerEnd = rayOrigin + fireDir * fireRange;
                SpawnTracer(tracerStart, tracerEnd);
            }

            if (drawDebugShot)
            {
                Debug.DrawLine(rayOrigin, rayOrigin + fireDir * fireRange, Color.yellow, 0.1f);
            }
        }
    }

    private Vector3 ResolveFireDirection(Vector3 muzzlePos)
    {
        Vector3 aimForward = aimController != null ? aimController.AimForwardWorld : transform.forward;
        aimForward.y = 0f;

        if (aimForward.sqrMagnitude < 0.0001f)
        {
            aimForward = transform.forward;
            aimForward.y = 0f;
        }

        if (aimForward.sqrMagnitude < 0.0001f)
        {
            aimForward = Vector3.forward;
        }

        aimForward.Normalize();

        Vector3 dir = aimForward;

        if (aimController != null && aimController.HasAimPoint)
        {
            Vector3 toAim = aimController.AimPointWorld - muzzlePos;
            toAim.y = 0f;

            float sqrDist = toAim.sqrMagnitude;
            float minDistSqr = minAimDistanceFromMuzzle * minAimDistanceFromMuzzle;

            if (sqrDist > minDistSqr)
            {
                Vector3 candidate = toAim.normalized;
                float dot = Vector3.Dot(candidate, aimForward);

                // dot 太小，说明目标已经偏到枪口后侧或极端侧向了，逐渐钳回到屏幕朝前方向
                float safeT = Mathf.InverseLerp(minFireForwardDot, 1f, dot);
                dir = Vector3.Slerp(aimForward, candidate, safeT).normalized;
            }
        }

        if (spreadAngle > 0.001f)
        {
            float half = spreadAngle * 0.5f;
            float yaw = Random.Range(-half, half);
            dir = Quaternion.AngleAxis(yaw, Vector3.up) * dir;
        }

        return dir.normalized;
    }

    private void PlayMuzzleFlash()
    {
        if (muzzleFlashSystems == null)
        {
            return;
        }

        for (int i = 0; i < muzzleFlashSystems.Length; i++)
        {
            ParticleSystem ps = muzzleFlashSystems[i];
            if (ps == null)
            {
                continue;
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }
    }

    private void PlayShootAudio()
    {
        AudioOneShotService.PlayRandom2D(shootClips, shootSfxVolume, 0.98f, 1.03f);
    }

    private void PlayHitWallAudio(Vector3 hitPoint)
    {
        AudioOneShotService.PlayRandomAt(
            hitWallClips,
            hitPoint,
            hitWallSfxVolume,
            0.97f,
            1.04f,
            hitWallSpatialBlend,
            hitWallMinDistance,
            hitWallMaxDistance
        );
    }

    private void SpawnTracer(Vector3 start, Vector3 end)
    {
        if (tracerPrefab == null)
        {
            return;
        }

        Vector3 dir = end - start;
        float rawLength = dir.magnitude;
        if (rawLength <= 0.0001f)
        {
            return;
        }

        Vector3 forward = dir / rawLength;

        float visualLength = Mathf.Max(0.35f, rawLength * tracerLengthScale);
        visualLength = Mathf.Min(visualLength, rawLength);

        float maxForwardBias = Mathf.Max(0f, rawLength - visualLength * 0.5f);
        float forwardBias = Mathf.Min(tracerForwardBias, maxForwardBias);

        Transform parent = _vfxRoot != null ? _vfxRoot : null;
        GameObject go = Instantiate(tracerPrefab, Vector3.zero, Quaternion.identity, parent);

        go.transform.position = start + forward * (visualLength * 0.5f + forwardBias);
        go.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        Vector3 baseScale = tracerPrefab.transform.localScale;
        go.transform.localScale = new Vector3(baseScale.x, baseScale.y, baseScale.z * visualLength);

        Destroy(go, tracerLifeTime);
    }

    private void SpawnOneShotVfx(GameObject prefab, Vector3 pos, Quaternion rot)
    {
        if (prefab == null)
        {
            return;
        }

        Transform parent = _vfxRoot != null ? _vfxRoot : null;
        GameObject go = Instantiate(prefab, pos, rot, parent);
        Destroy(go, hitVfxLifeTime);
    }
}
