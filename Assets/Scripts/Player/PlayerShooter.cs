// Assets/Scripts/Player/PlayerShooter.cs
// 总注释：挂玩家预制体。玩家射击入口；处理 LMB 连射、射线命中、tracer、枪焰、后坐力、射击/命中轻抖、轻 hit stop，以及 Fury 双持双枪与命中爆炸。

using System.Collections.Generic;
using LiangWu.GameFeel;
using UnityEngine;

public sealed class PlayerShooter : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private PlayerAimController aimController;
    [SerializeField] private WeaponKickPresenter weaponKickPresenter;
    [SerializeField] private Transform muzzle;
    [SerializeField] private Transform muzzle2;
    [SerializeField] private GameObject rightHand;
    [SerializeField] private GameObject rightHand2;

    [Header("Weapon")]
    [SerializeField] private int bulletDamage = 1;
    [SerializeField] private float fireRate = 10f;
    [SerializeField] private float fireRange = 60f;
    [SerializeField] private float spreadAngle = 2.2f;
    [SerializeField] private LayerMask hitMask;

    [Header("Tracer")]
    [SerializeField] private GameObject tracerPrefab;
    [SerializeField] private float tracerLifeTime = 0.06f;
    [SerializeField] private float tracerLengthScale = 0.75f;
    [SerializeField] private float tracerStartOffset = 0.18f;
    [SerializeField] private float tracerForwardBias = 0.05f;
    [SerializeField] private bool spawnTracerOnMiss = true;

    [Header("Muzzle Flash")]
    [SerializeField] private ParticleSystem[] muzzleFlashSystems;
    [SerializeField] private ParticleSystem[] muzzleFlashSystems2;

    [Header("Fire Solve")]
    [SerializeField] private float startForwardOffset = 0.08f;
    [SerializeField] private float minAimDistanceFromMuzzle = 0.65f;
    [SerializeField, Range(-1f, 1f)] private float minFireForwardDot = 0.15f;

    [Header("Optional VFX")]
    [SerializeField] private GameObject hitEnemyVfxPrefab;
    [SerializeField] private GameObject hitWallVfxPrefab;
    [SerializeField] private GameObject furyExplosionVfxPrefab;
    [SerializeField] private float hitVfxLifeTime = 1.5f;

    [Header("Sfx")]
    [SerializeField] private AudioClip[] shootClips;
    [SerializeField] private float shootSfxVolume = 0.92f;
    [SerializeField] private AudioClip[] hitWallClips;
    [SerializeField] private float hitWallSfxVolume = 0.90f;
    [SerializeField, Range(0f, 1f)] private float hitWallSpatialBlend = 0.92f;
    [SerializeField] private float hitWallMinDistance = 2f;
    [SerializeField] private float hitWallMaxDistance = 22f;

    [Header("Camera Shake")]
    [SerializeField] private float fireShakeAmplitude = 0.028f;
    [SerializeField] private float fireShakeFrequency = 17f;
    [SerializeField] private float fireShakeDuration = 0.05f;
    [SerializeField] private float furyFireShakeMultiplier = 1.22f;
    [SerializeField] private float hitEnemyShakeAmplitude = 0.055f;
    [SerializeField] private float hitEnemyShakeFrequency = 20f;
    [SerializeField] private float hitEnemyShakeDuration = 0.07f;
    [SerializeField] private float hitWallShakeAmplitude = 0.035f;
    [SerializeField] private float hitWallShakeFrequency = 18f;
    [SerializeField] private float hitWallShakeDuration = 0.05f;
    [SerializeField] private float furyExplosionShakeAmplitude = 0.085f;
    [SerializeField] private float furyExplosionShakeFrequency = 22f;
    [SerializeField] private float furyExplosionShakeDuration = 0.08f;

    [Header("Hit Stop")]
    [SerializeField] private float hitEnemyStopDuration = 0.022f;
    [SerializeField] private float hitEnemyStopTimeScale = 0.12f;
    [SerializeField] private float furyExplosionStopDuration = 0.035f;
    [SerializeField] private float furyExplosionStopTimeScale = 0.08f;

    [Header("Fury")]
    [SerializeField] private float furyFireRateMultiplier = 1.20f;
    [SerializeField] private float furySpreadMultiplier = 1.10f;
    [SerializeField] private float furyDamageMultiplier = 1.00f;
    [SerializeField] private float furyExplosionRadius = 1.8f;
    [SerializeField] private int furyExplosionDamage = 1;
    [SerializeField] private float furyExplosionVfxScale = 1.45f;

    [Header("Debug")]
    [SerializeField] private bool autoFindRefs = true;
    [SerializeField] private bool autoFindMuzzleFlashSystems = true;
    [SerializeField] private bool autoFindVfxRoot = true;
    [SerializeField] private bool drawDebugShot = false;

    private float _nextFireTime;
    private Transform _vfxRoot;
    private bool _furyActive;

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

        if (muzzle2 == null)
        {
            Transform found = transform.Find("VisualRoot/GunPivot/Muzzle_2");
            if (found != null)
            {
                muzzle2 = found;
            }
        }

        if (rightHand == null)
        {
            Transform found = transform.Find("VisualRoot/GunPivot/RightHand");
            if (found != null)
            {
                rightHand = found.gameObject;
            }
        }

        if (rightHand2 == null)
        {
            Transform found = transform.Find("VisualRoot/GunPivot/RightHand_2");
            if (found != null)
            {
                rightHand2 = found.gameObject;
            }
        }

        if (autoFindMuzzleFlashSystems && (muzzleFlashSystems == null || muzzleFlashSystems.Length == 0) && muzzle != null)
        {
            muzzleFlashSystems = muzzle.GetComponentsInChildren<ParticleSystem>(true);
        }

        if (autoFindMuzzleFlashSystems && (muzzleFlashSystems2 == null || muzzleFlashSystems2.Length == 0) && muzzle2 != null)
        {
            muzzleFlashSystems2 = muzzle2.GetComponentsInChildren<ParticleSystem>(true);
        }

        if (autoFindVfxRoot && GameManager.Instance != null && GameManager.Instance.Refs != null)
        {
            _vfxRoot = GameManager.Instance.Refs.vfxRoot;
        }

        ApplyFuryVisual(false);
    }

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
        GameSignals.OnRunEnded += HandleRunEnded;
        GameSignals.OnFuryStarted += HandleFuryStarted;
        GameSignals.OnFuryEnded += HandleFuryEnded;
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
        GameSignals.OnRunEnded -= HandleRunEnded;
        GameSignals.OnFuryStarted -= HandleFuryStarted;
        GameSignals.OnFuryEnded -= HandleFuryEnded;

        ApplyFuryVisual(false);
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
        _nextFireTime = Time.time + (1f / Mathf.Max(0.01f, GetCurrentFireRate()));
    }

    private void HandleRunStarted()
    {
        _nextFireTime = 0f;
        _furyActive = false;
        ApplyFuryVisual(false);
    }

    private void HandleRunEnded()
    {
        _furyActive = false;
        ApplyFuryVisual(false);
    }

    private void HandleFuryStarted()
    {
        _furyActive = true;
        ApplyFuryVisual(true);
    }

    private void HandleFuryEnded()
    {
        _furyActive = false;
        ApplyFuryVisual(false);
    }

    private float GetCurrentFireRate()
    {
        float fireRateMul = RunUpgradeService.FireRateMultiplier;
        float currentFireRate = fireRate * Mathf.Max(0.1f, fireRateMul);
        return _furyActive ? currentFireRate * Mathf.Max(0.1f, furyFireRateMultiplier) : currentFireRate;
    }

    private void FireOnce()
    {
        float fireShakeMul = _furyActive ? Mathf.Max(1f, furyFireShakeMultiplier) : 1f;
        CameraShakeService.RequestShake(
            fireShakeAmplitude * fireShakeMul,
            fireShakeFrequency,
            fireShakeDuration,
            new Vector3(1f, 0.25f, 1f));

        weaponKickPresenter?.PlayFireKick(_furyActive ? 1.08f : 1f);
        PlayShootAudio();

        if (_furyActive && muzzle2 != null && muzzle2.gameObject.activeInHierarchy)
        {
            FireSingleShot(muzzle, muzzleFlashSystems, additionalYaw: -1.4f);
            FireSingleShot(muzzle2, muzzleFlashSystems2, additionalYaw: 1.4f);
            return;
        }

        FireSingleShot(muzzle, muzzleFlashSystems, additionalYaw: 0f);
    }

    private void FireSingleShot(Transform shotMuzzle, ParticleSystem[] shotFlashSystems, float additionalYaw)
    {
        if (shotMuzzle == null)
        {
            return;
        }

        Vector3 muzzlePos = shotMuzzle.position;
        Vector3 fireDir = ResolveFireDirection(muzzlePos, additionalYaw);
        Vector3 rayOrigin = muzzlePos + fireDir * startForwardOffset;

        PlayMuzzleFlash(shotFlashSystems);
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
                    amount = GetCurrentBulletDamage(),
                    hitPoint = hit.point,
                    hitDir = fireDir,
                    sourceType = DamageSourceType.Bullet,
                    sourceObject = gameObject
                };

                damageable.ApplyDamage(damage);
                SpawnOneShotVfx((_furyActive && furyExplosionVfxPrefab != null) ? furyExplosionVfxPrefab : hitEnemyVfxPrefab, hit.point, Quaternion.LookRotation(hit.normal));

                CameraShakeService.RequestShake(hitEnemyShakeAmplitude, hitEnemyShakeFrequency, hitEnemyShakeDuration, new Vector3(1f, 0.3f, 1f));
                if (hitEnemyStopDuration > 0f)
                {
                    HitStopService.Request(hitEnemyStopDuration, hitEnemyStopTimeScale, priority: 2);
                }

                if (_furyActive)
                {
                    ApplyFuryExplosion(hit.point, damageable, hit.collider.transform.root);
                }
            }
            else
            {
                GameSignals.OnBulletHitWall?.Invoke(hit.point, hit.normal);
                SpawnOneShotVfx(hitWallVfxPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                PlayHitWallAudio(hit.point);
                CameraShakeService.RequestShake(hitWallShakeAmplitude, hitWallShakeFrequency, hitWallShakeDuration, new Vector3(1f, 0.18f, 1f));

                if (_furyActive)
                {
                    ApplyFuryExplosion(hit.point, null, null);
                }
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

    private int GetCurrentBulletDamage()
    {
        float damageMul = RunUpgradeService.BulletDamageMultiplier;
        int damage = Mathf.Max(1, Mathf.RoundToInt(bulletDamage * Mathf.Max(0.1f, damageMul)));
        if (_furyActive)
        {
            damage = Mathf.Max(1, Mathf.RoundToInt(damage * Mathf.Max(0.1f, furyDamageMultiplier)));
        }
        return damage;
    }

    private Vector3 ResolveFireDirection(Vector3 muzzlePos, float additionalYaw)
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

                float safeT = Mathf.InverseLerp(minFireForwardDot, 1f, dot);
                dir = Vector3.Slerp(aimForward, candidate, safeT).normalized;
            }
        }

        float currentSpread = _furyActive ? spreadAngle * Mathf.Max(0.1f, furySpreadMultiplier) : spreadAngle;
        float half = currentSpread * 0.5f;
        float yaw = Random.Range(-half, half) + additionalYaw;
        dir = Quaternion.AngleAxis(yaw, Vector3.up) * dir;

        return dir.normalized;
    }

    private void ApplyFuryExplosion(Vector3 center, IDamageable primaryDamageable, Transform primaryRoot)
    {
        float radius = Mathf.Max(0.01f, furyExplosionRadius);
        Collider[] hits = Physics.OverlapSphere(center, radius, hitMask, QueryTriggerInteraction.Ignore);
        bool didDamageSomeone = false;
        HashSet<Transform> damagedRoots = new HashSet<Transform>();

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i];
            if (col == null)
            {
                continue;
            }

            Transform root = col.transform.root;
            if (primaryRoot != null && root == primaryRoot)
            {
                continue;
            }

            if (!damagedRoots.Add(root))
            {
                continue;
            }

            IDamageable damageable = col.GetComponentInParent<IDamageable>();
            if (damageable == null)
            {
                continue;
            }

            DamageInfo explosionDamage = new DamageInfo
            {
                amount = Mathf.Max(1, furyExplosionDamage),
                hitPoint = center,
                hitDir = (root.position - center).sqrMagnitude > 0.0001f ? (root.position - center).normalized : transform.forward,
                sourceType = DamageSourceType.Explosion,
                sourceObject = gameObject
            };

            damageable.ApplyDamage(explosionDamage);
            didDamageSomeone = true;
        }

        SpawnFuryExplosionVfx(center);
        CameraShakeService.RequestShake(furyExplosionShakeAmplitude, furyExplosionShakeFrequency, furyExplosionShakeDuration, new Vector3(1f, 0.35f, 1f));

        if (didDamageSomeone && furyExplosionStopDuration > 0f)
        {
            HitStopService.Request(furyExplosionStopDuration, furyExplosionStopTimeScale, priority: 3);
        }
    }

    private void SpawnFuryExplosionVfx(Vector3 pos)
    {
        GameObject sourcePrefab = furyExplosionVfxPrefab != null
            ? furyExplosionVfxPrefab
            : (hitEnemyVfxPrefab != null ? hitEnemyVfxPrefab : hitWallVfxPrefab);

        if (sourcePrefab == null)
        {
            return;
        }

        Transform parent = _vfxRoot != null ? _vfxRoot : null;
        GameObject go = Instantiate(sourcePrefab, pos, Quaternion.identity, parent);
        go.transform.localScale *= furyExplosionVfxScale;
        Destroy(go, hitVfxLifeTime);
    }

    private void ApplyFuryVisual(bool active)
    {
        if (rightHand != null)
        {
            rightHand.SetActive(!active);
        }

        if (rightHand2 != null)
        {
            rightHand2.SetActive(active);
        }

        if (muzzle2 != null)
        {
            muzzle2.gameObject.SetActive(active);
        }
    }

    private void PlayMuzzleFlash(ParticleSystem[] flashSystems)
    {
        if (flashSystems == null)
        {
            return;
        }

        for (int i = 0; i < flashSystems.Length; i++)
        {
            ParticleSystem ps = flashSystems[i];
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
