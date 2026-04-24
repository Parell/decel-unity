using UnityEngine;

namespace Decel
{
    internal static class VesselCombat
    {
        public static void GatherContacts(Vessel vessel)
        {
            vessel.enemies.Clear();
            if (!vessel.body || vessel.body.rb == null) { return; }
            if (PhysicsManager.Instance == null) { return; }
            float rangeSqr = PhysicsManager.physicsRange * PhysicsManager.physicsRange;
            foreach (var candidate in PhysicsManager.bodies)
            {
                if (!candidate || candidate == vessel.body || candidate.faction == 0) { continue; }
                if (candidate.type == BodyType.Celestial || candidate.type == BodyType.Bullet || candidate.type == BodyType.Temporary) { continue; }
                var rel = candidate.rb.position - vessel.body.rb.position;
                if (rel.sqrMagnitude > rangeSqr) { continue; }
                if (candidate.faction != vessel.body.faction) { vessel.enemies.Add(candidate); }
            }
        }

        public static void EvaluateLocalVesselTarget(Vessel vessel)
        {
            if (!vessel.body || vessel.body.type != BodyType.Vessel || vessel.body.faction == 0 || PhysicsManager.Instance == null) { return; }
            Body best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < PhysicsManager.bodies.Count; i++)
            {
                var e = PhysicsManager.bodies[i];
                if (!IsValidVesselTarget(vessel, e, false)) { continue; }
                float s = ComputeTargetUtility(vessel, e, null, false);
                if (s > bestScore) { bestScore = s; best = e; }
            }

            Body current = vessel.targetBody;
            float currentScore = current && IsValidVesselTarget(vessel, current, false) ? ComputeTargetUtility(vessel, current, null, false) : float.NegativeInfinity;

            if (best && current && currentScore > float.NegativeInfinity && best != current && bestScore < currentScore + vessel.targetSwitchMargin) { return; }
            if (best && bestScore > 0.05f) { AssignPrimaryTarget(vessel, best, false); return; }

            if (!current || currentScore < 0.05f) { AssignPrimaryTarget(vessel, null, false); }
        }

        public static void MissileScoreEvaluation(Vessel vessel)
        {
            if (vessel.enemies.Count == 0) { AssignPrimaryTarget(vessel, null, false); return; }
            Body best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < vessel.enemies.Count; i++)
            {
                var e = vessel.enemies[i];
                if (!e || e.type != BodyType.Vessel || !IsValidEnemyTarget(vessel, e)) { continue; }
                float s = ComputeTargetUtility(vessel, e, null);
                if (s > bestScore) { bestScore = s; best = e; }
            }

            Body current = vessel.targetBody;
            float currentScore = current && IsValidVesselTarget(vessel, current) ? ComputeTargetUtility(vessel, current, null) : float.NegativeInfinity;

            if (best && current && currentScore > float.NegativeInfinity && best != current && bestScore < currentScore + vessel.targetSwitchMargin) { return; }
            if (best) { AssignPrimaryTarget(vessel, best, true); return; }

            if (!current || currentScore == float.NegativeInfinity) { AssignPrimaryTarget(vessel, null, false); }
        }

        public static void UpdateWeaponSystems(Vessel vessel)
        {
            if (vessel.body == null || vessel.weaponsData == null) { return; }
            for (int i = 0; i < vessel.weaponsData.Length; i++)
            {
                var weapon = vessel.weaponsData[i];
                if (weapon == null || weapon.disabled || weapon.gun == null || !weapon.target) { continue; }
                if (!IsValidEnemyTarget(vessel, weapon.target) || !IsTargetWithinWeaponEnvelope(vessel, weapon, weapon.target, 1.1f))
                {
                    SetWeaponTarget(weapon, null);
                    continue;
                }

                var gun = weapon.gun;
                Vector3 gunPos = gun.transform.position;
                Vector3 shooterVel = vessel.body.rb.GetPointVelocity(gunPos);
                Vector3 shooterAccel = vessel.body ? (Vector3)vessel.body.bodyData.acceleration : Vector3.zero;
                float maxLeadTime = weapon.range / Mathf.Max(1f, gun.muzzleVelocity);
                Vector3 aim = weapon.target.rb.position;
                if (gun.muzzleVelocity > 0f)
                {
                    Vector3 relPos = weapon.target.rb.position - gunPos;
                    Vector3 relVel = weapon.target.rb.velocity - shooterVel;
                    Vector3 relAccel = (Vector3)weapon.target.bodyData.acceleration - shooterAccel;
                    float interceptTime;
                    float timeCap = Mathf.Max(0.1f, maxLeadTime);
                    if (PhysicsManager.NumericalTimeToCollision(relPos, relVel, relAccel, gun.muzzleVelocity, timeCap, out interceptTime))
                    {
                        Vector3 predictedOffset = PhysicsManager.PredictPosition(relPos, relVel, relAccel, interceptTime);
                        if (predictedOffset.sqrMagnitude >= 1e-8f)
                        {
                            Vector3 aimDirection = predictedOffset.normalized;
                            Vector3 directDirection = relPos.sqrMagnitude > 1e-8f ? relPos.normalized : vessel.transform.forward;
                            if (Vector3.Dot(aimDirection, directDirection) < 0f)
                            {
                                predictedOffset = relPos;
                            }

                            aim = gunPos + predictedOffset;
                        }
                    }
                }

                if (weapon.turret)
                {
                    weapon.turret.aimPosition = aim;
                    if (weapon.turret.isAimed && weapon.kind == Vessel.WeaponKind.Kinetic) { gun.FireSingleShot(); }
                }
                else if (weapon.kind == Vessel.WeaponKind.Kinetic)
                {
                    gun.FireSingleShot();
                }
            }
        }

        public static void EvaluateWeaponTargets(Vessel vessel)
        {
            if (vessel.weaponsData == null || vessel.weaponsData.Length == 0 || vessel.enemies.Count == 0 || !vessel.body) { return; }
            for (int w = 0; w < vessel.weaponsData.Length; w++)
            {
                var weapon = vessel.weaponsData[w];
                if (weapon == null || weapon.disabled || weapon.gun == null) { if (weapon != null) { SetWeaponTarget(weapon, null); } continue; }

                Body currentTarget = weapon.target;
                if (weapon.kind == Vessel.WeaponKind.Missile && currentTarget && currentTarget.type == BodyType.Missile)
                {
                    SetWeaponTarget(weapon, null);
                    continue;
                }

                bool currentValid = currentTarget && IsValidEnemyTarget(vessel, currentTarget) && IsTargetWithinWeaponEnvelope(vessel, weapon, currentTarget, 1.25f);
                if (!currentValid && currentTarget != null) { SetWeaponTarget(weapon, null); continue; }

                float currentScore = currentValid ? ComputeTargetUtility(vessel, currentTarget, weapon) : float.NegativeInfinity;
                Body bestTarget = currentValid ? currentTarget : null;
                float bestScore = currentScore;
                bool isKinetic = weapon.kind == Vessel.WeaponKind.Kinetic;

                if (isKinetic)
                {
                    for (int i = 0; i < vessel.enemies.Count; i++)
                    {
                        var e = vessel.enemies[i];
                        if (!IsValidEnemyTarget(vessel, e) || e.type != BodyType.Missile || !IsTargetWithinWeaponEnvelope(vessel, weapon, e, 1.2f)) { continue; }
                        float s = ComputeTargetUtility(vessel, e, weapon) + 0.25f;
                        if (s > bestScore) { bestScore = s; bestTarget = e; }
                    }
                }

                if (!bestTarget)
                {
                    for (int i = 0; i < vessel.enemies.Count; i++)
                    {
                        var e = vessel.enemies[i];
                        if (!IsValidEnemyTarget(vessel, e) || !IsTargetWithinWeaponEnvelope(vessel, weapon, e, 1.25f)) { continue; }
                        if (weapon.kind == Vessel.WeaponKind.Missile && e.type == BodyType.Missile) { continue; }
                        float s = ComputeTargetUtility(vessel, e, weapon);
                        if (isKinetic && e.type == BodyType.Missile) { s += 0.15f; }
                        if (s > bestScore) { bestScore = s; bestTarget = e; }
                    }
                }

                float minScore = weapon.kind == Vessel.WeaponKind.Missile ? vessel.missileMinShotScore * 0.75f : 0.2f;
                if (currentValid && currentScore >= minScore && (bestTarget == currentTarget || bestScore < currentScore + vessel.targetSwitchMargin)) { continue; }

                if (bestTarget && bestScore >= minScore) { SetWeaponTarget(weapon, bestTarget); }
                else if (!currentValid) { SetWeaponTarget(weapon, null); }
            }
        }

        public static void TryFireMissileWeapons(Vessel vessel)
        {
            if (!vessel.body || vessel.body.type != BodyType.Vessel || vessel.weaponsData == null) { return; }
            int fired = 0;
            for (int i = 0; i < vessel.weaponsData.Length; i++)
            {
                var w = vessel.weaponsData[i];
                if (w == null || w.disabled || w.gun == null || !w.target || w.kind != Vessel.WeaponKind.Missile) { continue; }
                if (!IsValidEnemyTarget(vessel, w.target) || !IsTargetWithinWeaponEnvelope(vessel, w, w.target, 1.1f) || !w.gun.hasAmmo) { continue; }
                if (w.turret && !w.turret.isAimed) { continue; }
                if (ComputeTargetUtility(vessel, w.target, w) < vessel.missileMinShotScore) { continue; }
                if (w.gun.FireSingleShot()) { fired++; if (fired >= 1) { break; } }
            }
        }

        public static void AssignPrimaryTarget(Vessel vessel, Body newTarget, bool countAsMissile)
        {
            bool shouldCount = countAsMissile && newTarget;
            if (vessel.targetBody == newTarget && vessel.targetBodyCountedAsMissile == shouldCount) { return; }
            if (vessel.targetBody && vessel.targetBodyCountedAsMissile) { vessel.targetBody.missilesTargetingCount = Mathf.Max(0, vessel.targetBody.missilesTargetingCount - 1); }
            vessel.targetBody = newTarget;
            vessel.targetBodyCountedAsMissile = shouldCount;
            if (vessel.targetBody && vessel.targetBodyCountedAsMissile) { vessel.targetBody.missilesTargetingCount++; }
        }

        public static bool IsValidEnemyTarget(Vessel vessel, Body c, bool requirePhysicsRange = true)
        {
            if (!c || !c.isActiveAndEnabled || !vessel.body || !vessel.body.rb || !c.rb || c == vessel.body) { return false; }
            if (c.faction == 0 || c.faction == vessel.body.faction) { return false; }
            if (c.type == BodyType.Celestial || c.type == BodyType.Bullet || c.type == BodyType.Temporary) { return false; }
            if (PhysicsManager.Instance == null) { return false; }
            if (!requirePhysicsRange) { return true; }
            var rel = c.rb.position - vessel.body.rb.position;
            return rel.sqrMagnitude <= PhysicsManager.physicsRange * PhysicsManager.physicsRange;
        }

        public static bool IsValidVesselTarget(Vessel vessel, Body c, bool requirePhysicsRange = true) { return IsValidEnemyTarget(vessel, c, requirePhysicsRange) && c.type == BodyType.Vessel; }

        public static float ComputeTargetUtility(Vessel vessel, Body enemy, Vessel.WeaponData ctx, bool requirePhysicsRange = true)
        {
            if (!IsValidEnemyTarget(vessel, enemy, requirePhysicsRange)) { return float.NegativeInfinity; }
            Vector3 relPos = enemy.rb.position - vessel.body.rb.position;
            Vector3 relVel = enemy.rb.velocity - vessel.body.rb.velocity;
            float distance = relPos.magnitude;
            float usableRange = ctx != null ? ctx.range : vessel.effectiveRange;
            float rangeNorm = distance / Mathf.Max(1f, usableRange);

            float timeToEngage;
            float horizon;
            if (ctx != null && ctx.gun != null)
            {
                float muzzle = Mathf.Max(1f, ctx.gun.muzzleVelocity);
                timeToEngage = distance / muzzle;
                horizon = Mathf.Max(1f, usableRange / muzzle);
            }
            else
            {
                float closeSpeed = Mathf.Max(1f, Mathf.Max(vessel.closingSpeed, vessel.mover ? vessel.mover.maxAcceleration : 0f));
                timeToEngage = distance / closeSpeed;
                horizon = 30f;
            }

            float timeScore = 1f - Mathf.Clamp01(timeToEngage / horizon);
            float distanceScore = 1f - Mathf.Clamp01(rangeNorm);

            float closure = 0.5f;
            if (relVel.sqrMagnitude > 1e-6f && relPos.sqrMagnitude > 1e-6f)
            {
                float closeDot = -Vector3.Dot(relVel.normalized, relPos.normalized);
                closure = Mathf.Clamp01((closeDot + 1f) * 0.5f);
            }

            float exposure = Mathf.Clamp01((enemy.targetingCount * 0.25f) + (enemy.missilesTargetingCount * 0.35f));
            float overkill = 1f - Mathf.Clamp01(enemy.targetingCount / 3f);
            float targetMass = Mathf.Clamp01((float)enemy.bodyData.mass / 500f);
            float targetAcceleration = Mathf.Clamp01((float)enemy.bodyData.acceleration.magnitude / Mathf.Max(1f, vessel.mover ? vessel.mover.maxAcceleration : vessel.closingSpeed));

            float weighted =
                (vessel.scoreTimeWeight * timeScore) +
                (vessel.scoreDistanceWeight * distanceScore) +
                (vessel.scoreClosureWeight * closure) +
                (vessel.scoreOverkillWeight * overkill) +
                (vessel.scoreExposureWeight * exposure) +
                (vessel.scoreTargetMassWeight * targetMass) +
                (vessel.scoreTargetAccelerationWeight * (1f - targetAcceleration));
            float norm = Mathf.Max(1e-3f,
                vessel.scoreTimeWeight +
                vessel.scoreDistanceWeight +
                vessel.scoreClosureWeight +
                vessel.scoreOverkillWeight +
                vessel.scoreExposureWeight +
                vessel.scoreTargetMassWeight +
                vessel.scoreTargetAccelerationWeight);
            return Mathf.Clamp01(weighted / norm);
        }

        private static void SetWeaponTarget(Vessel.WeaponData weapon, Body newTarget)
        {
            if (weapon == null || weapon.target == newTarget) { return; }
            if (weapon.target) { weapon.target.targetingCount = Mathf.Max(0, weapon.target.targetingCount - 1); }
            weapon.target = newTarget;
            if (weapon.target) { weapon.target.targetingCount++; }
        }

        private static bool IsTargetWithinWeaponEnvelope(Vessel vessel, Vessel.WeaponData weapon, Body target, float rangeScale = 1f)
        {
            if (!vessel.body || !vessel.body.rb || !target || !target.rb) { return false; }
            float range = weapon != null ? weapon.range : vessel.effectiveRange;
            float scaled = Mathf.Max(10f, range * Mathf.Max(0.1f, rangeScale));
            return (target.rb.position - vessel.body.rb.position).sqrMagnitude <= scaled * scaled;
        }
    }
}
