// Assets/Scripts/Core/Physics/KinematicCapsuleMotor.cs
// 总注释：给 Transform 驱动的角色做一个很轻量的伪物理运动器。

using UnityEngine;

public static class KinematicCapsuleMotor
{
    private const int MaxHitCount = 16;
    private const int MaxOverlapCount = 24;

    private static readonly RaycastHit[] CastHits = new RaycastHit[MaxHitCount];
    private static readonly Collider[] OverlapHits = new Collider[MaxOverlapCount];

    public static Vector3 MoveAndSlide(
        Transform root,
        CapsuleCollider capsule,
        Vector3 displacement,
        LayerMask collisionMask,
        float skinWidth = 0.02f,
        int slideIterations = 3,
        int depenetrationIterations = 2)
    {
        if (root == null || capsule == null)
        {
            return root != null ? root.position : Vector3.zero;
        }

        if (displacement.sqrMagnitude <= 0.0000001f)
        {
            ResolveOverlaps(root, capsule, collisionMask, skinWidth, depenetrationIterations);
            return root.position;
        }

        skinWidth = Mathf.Clamp(skinWidth, 0.001f, 0.1f);
        slideIterations = Mathf.Clamp(slideIterations, 1, 6);
        depenetrationIterations = Mathf.Clamp(depenetrationIterations, 0, 4);

        ResolveOverlaps(root, capsule, collisionMask, skinWidth, depenetrationIterations);

        Vector3 remaining = displacement;
        for (int i = 0; i < slideIterations; i++)
        {
            float remainingDistance = remaining.magnitude;
            if (remainingDistance <= 0.0001f)
            {
                break;
            }

            Vector3 direction = remaining / remainingDistance;
            GetWorldCapsule(capsule, out Vector3 p0, out Vector3 p1, out float radius);
            float castRadius = Mathf.Max(0.001f, radius - skinWidth);

            int hitCount = Physics.CapsuleCastNonAlloc(
                p0,
                p1,
                castRadius,
                direction,
                CastHits,
                remainingDistance + skinWidth,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            bool hasBlockingHit = false;
            float nearestDistance = float.MaxValue;
            Vector3 nearestNormal = Vector3.up;

            for (int h = 0; h < hitCount; h++)
            {
                RaycastHit hit = CastHits[h];
                if (!IsValidBlockingHit(root, capsule, hit.collider))
                {
                    continue;
                }

                if (hit.distance < nearestDistance)
                {
                    nearestDistance = hit.distance;
                    nearestNormal = hit.normal;
                    hasBlockingHit = true;
                }
            }

            if (!hasBlockingHit)
            {
                root.position += remaining;
                break;
            }

            float safeDistance = Mathf.Max(0f, nearestDistance - skinWidth);
            if (safeDistance > 0.0001f)
            {
                root.position += direction * safeDistance;
            }

            ResolveOverlaps(root, capsule, collisionMask, skinWidth, depenetrationIterations);

            Vector3 leftover = direction * Mathf.Max(0f, remainingDistance - safeDistance);
            remaining = Vector3.ProjectOnPlane(leftover, nearestNormal);
        }

        ResolveOverlaps(root, capsule, collisionMask, skinWidth, depenetrationIterations);
        return root.position;
    }

    public static Vector3 ComputeSeparationOffset(
        Transform root,
        CapsuleCollider capsule,
        LayerMask separationMask,
        float separationDistance,
        float maxOffset)
    {
        if (root == null || capsule == null || separationDistance <= 0f || maxOffset <= 0f)
        {
            return Vector3.zero;
        }

        GetWorldCapsule(capsule, out Vector3 p0, out Vector3 p1, out float radius);
        float overlapRadius = radius + separationDistance;

        int count = Physics.OverlapCapsuleNonAlloc(
            p0,
            p1,
            overlapRadius,
            OverlapHits,
            separationMask,
            QueryTriggerInteraction.Ignore);

        Vector3 totalOffset = Vector3.zero;
        int validCount = 0;

        for (int i = 0; i < count; i++)
        {
            Collider other = OverlapHits[i];
            if (!IsValidBlockingHit(root, capsule, other))
            {
                continue;
            }

            if (!Physics.ComputePenetration(
                    capsule, capsule.transform.position, capsule.transform.rotation,
                    other, other.transform.position, other.transform.rotation,
                    out Vector3 direction, out float distance))
            {
                continue;
            }

            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.00001f)
            {
                Vector3 fallback = root.position - other.bounds.center;
                fallback.y = 0f;
                if (fallback.sqrMagnitude > 0.00001f)
                {
                    direction = fallback.normalized;
                }
                else
                {
                    continue;
                }
            }
            else
            {
                direction.Normalize();
            }

            float push = Mathf.Min(distance + 0.01f, maxOffset);
            totalOffset += direction * push;
            validCount++;
        }

        if (validCount <= 0)
        {
            return Vector3.zero;
        }

        Vector3 averaged = totalOffset / validCount;
        averaged.y = 0f;
        if (averaged.magnitude > maxOffset)
        {
            averaged = averaged.normalized * maxOffset;
        }

        return averaged;
    }

    private static void ResolveOverlaps(
        Transform root,
        CapsuleCollider capsule,
        LayerMask collisionMask,
        float skinWidth,
        int depenetrationIterations)
    {
        for (int iteration = 0; iteration < depenetrationIterations; iteration++)
        {
            GetWorldCapsule(capsule, out Vector3 p0, out Vector3 p1, out float radius);
            float queryRadius = Mathf.Max(0.001f, radius - skinWidth * 0.5f);

            int count = Physics.OverlapCapsuleNonAlloc(
                p0,
                p1,
                queryRadius,
                OverlapHits,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            Vector3 totalPush = Vector3.zero;
            int validCount = 0;

            for (int i = 0; i < count; i++)
            {
                Collider other = OverlapHits[i];
                if (!IsValidBlockingHit(root, capsule, other))
                {
                    continue;
                }

                if (Physics.ComputePenetration(
                        capsule, capsule.transform.position, capsule.transform.rotation,
                        other, other.transform.position, other.transform.rotation,
                        out Vector3 direction, out float distance))
                {
                    direction.y = 0f;
                    if (direction.sqrMagnitude <= 0.00001f)
                    {
                        continue;
                    }

                    totalPush += direction.normalized * (distance + skinWidth);
                    validCount++;
                }
            }

            if (validCount <= 0)
            {
                break;
            }

            Vector3 push = totalPush / validCount;
            push.y = 0f;
            root.position += push;
        }
    }

    private static bool IsValidBlockingHit(Transform root, CapsuleCollider selfCapsule, Collider other)
    {
        if (other == null)
        {
            return false;
        }

        if (other == selfCapsule)
        {
            return false;
        }

        if (root != null && other.transform.IsChildOf(root))
        {
            return false;
        }

        return true;
    }

    private static void GetWorldCapsule(CapsuleCollider capsule, out Vector3 p0, out Vector3 p1, out float radius)
    {
        Transform t = capsule.transform;
        Vector3 center = t.TransformPoint(capsule.center);

        Vector3 axis;
        float heightScale;
        float radiusScaleA;
        float radiusScaleB;

        switch (capsule.direction)
        {
            case 0:
                axis = t.right;
                heightScale = Mathf.Abs(t.lossyScale.x);
                radiusScaleA = Mathf.Abs(t.lossyScale.y);
                radiusScaleB = Mathf.Abs(t.lossyScale.z);
                break;
            case 2:
                axis = t.forward;
                heightScale = Mathf.Abs(t.lossyScale.z);
                radiusScaleA = Mathf.Abs(t.lossyScale.x);
                radiusScaleB = Mathf.Abs(t.lossyScale.y);
                break;
            default:
                axis = t.up;
                heightScale = Mathf.Abs(t.lossyScale.y);
                radiusScaleA = Mathf.Abs(t.lossyScale.x);
                radiusScaleB = Mathf.Abs(t.lossyScale.z);
                break;
        }

        radius = capsule.radius * Mathf.Max(radiusScaleA, radiusScaleB);
        float height = Mathf.Max(capsule.height * heightScale, radius * 2f);
        float halfSegment = Mathf.Max(0f, height * 0.5f - radius);

        p0 = center + axis * halfSegment;
        p1 = center - axis * halfSegment;
    }
}
