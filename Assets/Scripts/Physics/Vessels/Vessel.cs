using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        public enum VesselStates { None, Idle, Engage, Retreat, Ram }
        public enum AiManeuver { Idle, OffsetIntercept, Shadow, RetreatToEngage, CloseUnderSaturation }
        public enum AiRole { Anchor, Flanker, Support }
        private enum WeaponKind { Unknown, Kinetic, Missile }

        private class FleetState
        {
            public readonly List<Vessel> members = new List<Vessel>(8);
            public readonly Dictionary<Body, int> assignmentCounts = new Dictionary<Body, int>(16);
            public readonly Dictionary<int, Body> vesselAssignments = new Dictionary<int, Body>(16);
            public readonly Dictionary<int, AiRole> vesselRoles = new Dictionary<int, AiRole>(16);
            public Body primaryTarget;
            public float primaryTargetScore;
            public float lockedUntil;
            public float lastReplanTime;
        }

        private static readonly Dictionary<int, FleetState> fleetStates = new Dictionary<int, FleetState>(8);

        public bool controlable = true;
        public bool control;
        public VesselStates state;

        [SerializeField] private WeaponData[] weapons;
        [SerializeField] private float effectiveRange = 1000f;
        [SerializeField] private float closingSpeed = 10f;
        [SerializeField] private float closingOffset = 100f;
        [SerializeField] private int missileEvadeThreshold = 1;
        [SerializeField] private int missileAmmoEvadeThreshold = 3;
        [SerializeField] private int enemiesTargetingThreshold = 2;
        [SerializeField] private float evaluationInterval = 1f;
        private float nextEvaluationTime;

        [Header("AI Maneuver Tuning")]
        [SerializeField] private float desiredRangeMultiplier = 1.2f;
        [SerializeField] private float commitRangeMultiplier = 0.9f;
        [SerializeField] private float retreatRangeMultiplier = 1.4f;
        [SerializeField] private float farEngageMultiplier = 1.8f;
        [SerializeField] private float offsetFractionOfRange = 0.15f;
        [SerializeField] private float offsetMin = 50f;
        [SerializeField] private float offsetMax = 3000f;
        [SerializeField] private float maneuverMinHoldTime = 1.5f;
        [SerializeField] private float commitScoreThreshold = 0.25f;
        [SerializeField] private float saturationWindowMin = 0.8f;
        [SerializeField] private float saturationWindowMax = 1.6f;

        [Header("Fleet Coordination")]
        [SerializeField] private float fleetReplanInterval = 0.5f;
        [SerializeField] private float fleetTargetLockTime = 2.0f;
        [SerializeField] private float fleetSwitchMargin = 0.15f;
        [SerializeField] private float anchorRatio = 0.5f;
        [SerializeField] private float flankerRatio = 0.3f;

        [Header("Kill Probability Scoring")]
        [SerializeField] private float scoreTimeWeight = 0.30f;
        [SerializeField] private float scoreClosureWeight = 0.20f;
        [SerializeField] private float scoreVulnerabilityWeight = 0.20f;
        [SerializeField] private float scoreExposureWeight = 0.15f;
        [SerializeField] private float scoreThreatWeight = 0.10f;
        [SerializeField] private float scoreOverkillPenalty = 0.15f;
        [SerializeField] private float scoreDistancePenalty = 0.10f;
        [SerializeField] private float targetValueWeight = 0.35f;

        [Header("Missile Doctrine")]
        [SerializeField] private float missileMinShotScore = 0.62f;
        [SerializeField] private int missileBurstSize = 1;
        [SerializeField] private float missileBurstCooldown = 0.75f;
        [SerializeField] private float missileStaggerStep = 0.15f;
        [SerializeField] private bool missileUseSatWindowOnly = true;

        [SerializeField] private AiManeuver maneuver = AiManeuver.Idle;
        [SerializeField] private AiRole fleetRole = AiRole.Support;
        private float maneuverHoldUntil;
        private float offsetSign = 1f;
        private float nextOffsetFlipTime;
        private float missilePhaseOffset;
        private float nextMissileBurstTime;
        private bool fleetRegistered;
        private bool targetBodyCountedAsMissile;

        private float tapSpeed = 0.5f;
        private bool retrograde;
        private float lastTapTime;
        private bool isHolding;
        private float holdTimer;
        private float holdTime = 0.5f;

        [SerializeField] private Body targetBody;
        [HideInInspector] public Body body;
        private Mover mover;
        private Transform cameraTransform;
        private readonly List<Body> friendlies = new List<Body>(10);
        private readonly List<Body> enemies = new List<Body>(10);
        private readonly List<Body> fleetEnemyBuffer = new List<Body>(16);
        private readonly List<Vessel> fleetMemberBuffer = new List<Vessel>(8);

        private void Awake()
        {
            EnsureReferences();
            CacheWeaponKinds();
            missilePhaseOffset = Mathf.Abs(GetInstanceID() % 5) * missileStaggerStep;
            nextMissileBurstTime = Time.time + missilePhaseOffset;
        }

        private void OnEnable()
        {
            EnsureReferences();
            CacheWeaponKinds();
            RegisterFleetMember();
        }

        private void OnDisable()
        {
            CleanupTargetAssignments();
            UnregisterFleetMember();
        }

        private void OnDestroy()
        {
            CleanupTargetAssignments();
            UnregisterFleetMember();
        }

        private void Update()
        {
            if (!controlable) { return; }
            EnsureReferences();

            if (Time.time >= nextEvaluationTime)
            {
                nextEvaluationTime = Time.time + evaluationInterval + (Random.value * 0.1f);
                GatherContacts();

                if (body && body.type == BodyType.Missile)
                {
                    MissileScoreEvaluation();
                }

                if (body && body.type == BodyType.Vessel && !control)
                {
                    EvaluateVesselTargetAndFleetPlan();
                }

                WeaponScoreEvaluation();
            }

            UpdateWeaponAimingAndAutofire();

            if (control)
            {
                MovementInputs();
                return;
            }

            if (!body || !mover) { return; }

            if (body.type == BodyType.Missile)
            {
                if (!IsValidEnemyTarget(targetBody))
                {
                    state = VesselStates.Idle;
                    mover.mainEngine = 0;
                    mover.translation = Vector3.zero;
                    MissileScoreEvaluation();
                    return;
                }

                state = VesselStates.Ram;
                mover.Ram(targetBody);
                return;
            }

            if (body.type != BodyType.Vessel) { return; }

            if (!IsValidHullTarget(targetBody))
            {
                AssignPrimaryTarget(null, false);
            }

            if (!targetBody)
            {
                maneuver = AiManeuver.Idle;
                state = VesselStates.Idle;
                mover.translation = Vector3.zero;
                mover.mainEngine = 0;
                TryFireMissileWeapons();
                return;
            }

            UpdateAIManeuver();
            ApplyAIManeuver();
            TryFireMissileWeapons();
        }

        private void EnsureReferences()
        {
            if (!cameraTransform && Camera.main) { cameraTransform = Camera.main.transform; }
            if (!body) { body = GetComponent<Body>(); }
            if (!mover) { mover = GetComponent<Mover>(); }
        }

        private void GatherContacts()
        {
            friendlies.Clear();
            enemies.Clear();
            if (!body || body.rb == null) { return; }

            float rangeSqr = PhysicsManager.physicsRange * PhysicsManager.physicsRange;

            foreach (var candidate in PhysicsManager.bodies)
            {
                if (!candidate || candidate == body) { continue; }
                if (candidate.faction == 0) { continue; }
                if (candidate.type == BodyType.Celestial || candidate.type == BodyType.Bullet || candidate.type == BodyType.Temporary) { continue; }

                var relative = candidate.rb.position - body.rb.position;
                if (relative.sqrMagnitude > rangeSqr) { continue; }

                if (candidate.faction == body.faction) { friendlies.Add(candidate); }
                else { enemies.Add(candidate); }
            }
        }

        private void UpdateWeaponAimingAndAutofire()
        {
            if (weapons == null || body == null) { return; }

            for (int i = 0; i < weapons.Length; i++)
            {
                var weapon = weapons[i];
                if (weapon == null || weapon.gun == null || !weapon.target) { continue; }
                if (!IsValidEnemyTarget(weapon.target)) { SetWeaponTarget(weapon, null); continue; }

                var gun = weapon.gun;
                var target = weapon.target;
                var gunPosition = gun.transform.position;
                var relativePosition = target.rb.position - gunPosition;
                var relativeVelocity = target.rb.velocity - body.rb.GetPointVelocity(gunPosition);
                relativePosition += relativeVelocity * Time.fixedDeltaTime;

                float timeToCollision = relativePosition.sqrMagnitude / (relativeVelocity.sqrMagnitude + (gun.muzzleVelocity * gun.muzzleVelocity) + 1e-6f);
                Vector3 aimPoint = relativePosition + (relativeVelocity * timeToCollision);

                if (weapon.turret)
                {
                    weapon.turret.aimPosition = aimPoint;
                    if (weapon.turret.isAimed && GetWeaponKind(weapon) != WeaponKind.Missile)
                    {
                        gun.FireSingleShot();
                    }
                }
                else if (GetWeaponKind(weapon) != WeaponKind.Missile)
                {
                    gun.FireSingleShot();
                }
            }
        }

        private void EvaluateVesselTargetAndFleetPlan()
        {
            if (!body || body.type != BodyType.Vessel || body.faction == 0) { return; }

            var fleet = GetFleetState(body.faction, true);
            if (fleet == null) { return; }

            PruneFleetMembers(fleet);
            if (!fleet.members.Contains(this)) { fleet.members.Add(this); }

            bool hasHullEnemy = false;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] && enemies[i].type == BodyType.Vessel)
                {
                    hasHullEnemy = true;
                    break;
                }
            }

            if (!hasHullEnemy)
            {
                fleet.vesselAssignments.Remove(GetInstanceID());
                fleet.vesselRoles.Remove(GetInstanceID());
                AssignPrimaryTarget(null, false);
                fleetRole = AiRole.Support;
                return;
            }

            if (IsFleetLeader(fleet) && Time.time >= fleet.lastReplanTime + fleetReplanInterval)
            {
                ReplanFleet(fleet);
            }

            int id = GetInstanceID();
            if (fleet.vesselRoles.TryGetValue(id, out var plannedRole))
            {
                fleetRole = plannedRole;
            }
            else
            {
                fleetRole = AiRole.Support;
            }

            Body assignedTarget = null;
            if (fleet.vesselAssignments.TryGetValue(id, out var plannedTarget))
            {
                assignedTarget = plannedTarget;
            }

            if (!IsValidHullTarget(assignedTarget))
            {
                assignedTarget = SelectBestHullTarget(enemies, fleet);
            }

            AssignPrimaryTarget(assignedTarget, false);
        }

        private void ReplanFleet(FleetState fleet)
        {
            fleet.lastReplanTime = Time.time;
            PruneFleetMembers(fleet);
            BuildEnemyVesselListForFaction(body.faction, fleetEnemyBuffer);

            if (fleetEnemyBuffer.Count == 0 || fleet.members.Count == 0)
            {
                ClearFleetPlan(fleet);
                return;
            }

            Body bestCandidate = null;
            float bestCandidateScore = float.NegativeInfinity;
            float currentPrimaryScore = float.NegativeInfinity;

            for (int i = 0; i < fleetEnemyBuffer.Count; i++)
            {
                var enemy = fleetEnemyBuffer[i];
                float aggregateScore = 0f;

                for (int m = 0; m < fleet.members.Count; m++)
                {
                    var member = fleet.members[m];
                    if (!member) { continue; }
                    aggregateScore += Mathf.Max(0f, member.ComputeTargetUtility(enemy, null, 0));
                }

                if (enemy == fleet.primaryTarget)
                {
                    currentPrimaryScore = aggregateScore;
                }

                if (aggregateScore > bestCandidateScore)
                {
                    bestCandidateScore = aggregateScore;
                    bestCandidate = enemy;
                }
            }

            bool primaryValid = IsValidHullTargetForFaction(fleet.primaryTarget, body.faction);
            bool locked = Time.time < fleet.lockedUntil;
            bool switchAllowed = !locked;

            if (!primaryValid)
            {
                fleet.primaryTarget = bestCandidate;
                fleet.primaryTargetScore = bestCandidateScore;
                fleet.lockedUntil = Time.time + fleetTargetLockTime;
            }
            else
            {
                float threshold = fleet.primaryTargetScore + fleetSwitchMargin;
                bool challengerBetter = bestCandidate && bestCandidate != fleet.primaryTarget && bestCandidateScore > threshold;

                if (switchAllowed && challengerBetter)
                {
                    fleet.primaryTarget = bestCandidate;
                    fleet.primaryTargetScore = bestCandidateScore;
                    fleet.lockedUntil = Time.time + fleetTargetLockTime;
                }
                else
                {
                    if (currentPrimaryScore > float.NegativeInfinity)
                    {
                        fleet.primaryTargetScore = currentPrimaryScore;
                    }
                }
            }

            fleet.assignmentCounts.Clear();
            fleet.vesselAssignments.Clear();
            fleet.vesselRoles.Clear();

            fleetMemberBuffer.Clear();
            for (int i = 0; i < fleet.members.Count; i++)
            {
                var member = fleet.members[i];
                if (!member) { continue; }
                fleetMemberBuffer.Add(member);
            }

            fleetMemberBuffer.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));

            int count = fleetMemberBuffer.Count;
            int anchorCount = Mathf.Clamp(Mathf.RoundToInt(count * Mathf.Clamp01(anchorRatio)), 1, count);
            int flankerCount = Mathf.Clamp(Mathf.RoundToInt(count * Mathf.Clamp01(flankerRatio)), 0, count - anchorCount);

            for (int i = 0; i < count; i++)
            {
                var member = fleetMemberBuffer[i];
                if (!member) { continue; }

                AiRole role;
                if (i < anchorCount) { role = AiRole.Anchor; }
                else if (i < anchorCount + flankerCount) { role = AiRole.Flanker; }
                else { role = AiRole.Support; }

                int memberId = member.GetInstanceID();
                fleet.vesselRoles[memberId] = role;

                Body assigned = ChooseTargetForMember(member, role, fleet.primaryTarget, fleetEnemyBuffer, fleet.assignmentCounts);
                fleet.vesselAssignments[memberId] = assigned;

                if (assigned)
                {
                    if (!fleet.assignmentCounts.TryGetValue(assigned, out var assignments))
                    {
                        assignments = 0;
                    }
                    fleet.assignmentCounts[assigned] = assignments + 1;
                }
            }
        }
        private Body ChooseTargetForMember(Vessel member, AiRole role, Body primary, List<Body> candidates, Dictionary<Body, int> assignments)
        {
            if (!member || candidates.Count == 0) { return primary; }

            Body bestTarget = primary;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (!candidate) { continue; }

                if (!assignments.TryGetValue(candidate, out var assignmentCount))
                {
                    assignmentCount = 0;
                }

                float score = member.ComputeTargetUtility(candidate, null, assignmentCount);
                if (candidate == primary)
                {
                    if (role == AiRole.Anchor) { score += 0.25f; }
                    else if (role == AiRole.Support) { score += 0.15f; }
                    else { score += 0.08f; }
                }
                else
                {
                    if (role == AiRole.Anchor) { score -= 0.2f; }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = candidate;
                }
            }

            return bestTarget;
        }

        private void BuildEnemyVesselListForFaction(int faction, List<Body> buffer)
        {
            buffer.Clear();
            if (!body || body.rb == null) { return; }

            float rangeSqr = PhysicsManager.physicsRange * PhysicsManager.physicsRange;

            foreach (var candidate in PhysicsManager.bodies)
            {
                if (!candidate || candidate == body) { continue; }
                if (candidate.type != BodyType.Vessel) { continue; }
                if (candidate.faction == 0 || candidate.faction == faction) { continue; }

                var rel = candidate.rb.position - body.rb.position;
                if (rel.sqrMagnitude > rangeSqr) { continue; }

                buffer.Add(candidate);
            }
        }

        private bool IsFleetLeader(FleetState fleet)
        {
            Vessel leader = null;
            int bestId = int.MaxValue;
            for (int i = 0; i < fleet.members.Count; i++)
            {
                var member = fleet.members[i];
                if (!IsFleetMemberValid(member, body.faction)) { continue; }
                int id = member.GetInstanceID();
                if (id < bestId)
                {
                    bestId = id;
                    leader = member;
                }
            }

            return leader == this;
        }

        private void ClearFleetPlan(FleetState fleet)
        {
            fleet.primaryTarget = null;
            fleet.primaryTargetScore = 0f;
            fleet.assignmentCounts.Clear();
            fleet.vesselAssignments.Clear();
            fleet.vesselRoles.Clear();
        }

        private void PruneFleetMembers(FleetState fleet)
        {
            for (int i = fleet.members.Count - 1; i >= 0; i--)
            {
                var member = fleet.members[i];
                if (IsFleetMemberValid(member, body.faction)) { continue; }

                if (member)
                {
                    int id = member.GetInstanceID();
                    fleet.vesselAssignments.Remove(id);
                    fleet.vesselRoles.Remove(id);
                }

                fleet.members.RemoveAt(i);
            }
        }

        private bool IsFleetMemberValid(Vessel member, int faction)
        {
            if (!member || !member.body) { return false; }
            if (!member.controlable) { return false; }
            if (member.control) { return false; }
            if (member.body.type != BodyType.Vessel) { return false; }
            if (member.body.faction != faction) { return false; }
            return true;
        }

        private void RegisterFleetMember()
        {
            if (fleetRegistered) { return; }
            if (!body || body.type != BodyType.Vessel) { return; }
            if (body.faction == 0 || control) { return; }

            var state = GetFleetState(body.faction, true);
            if (state == null) { return; }
            if (!state.members.Contains(this)) { state.members.Add(this); }
            fleetRegistered = true;
        }

        private void UnregisterFleetMember()
        {
            if (!fleetRegistered || !body || body.faction == 0) { return; }

            if (fleetStates.TryGetValue(body.faction, out var state))
            {
                state.members.Remove(this);
                int id = GetInstanceID();
                state.vesselAssignments.Remove(id);
                state.vesselRoles.Remove(id);

                if (state.members.Count == 0)
                {
                    fleetStates.Remove(body.faction);
                }
            }

            fleetRegistered = false;
        }

        private FleetState GetFleetState(int faction, bool create)
        {
            if (faction == 0) { return null; }

            if (!fleetStates.TryGetValue(faction, out var state) && create)
            {
                state = new FleetState();
                fleetStates[faction] = state;
            }

            return state;
        }

        private void CleanupTargetAssignments()
        {
            AssignPrimaryTarget(null, false);

            if (weapons == null) { return; }
            for (int i = 0; i < weapons.Length; i++)
            {
                SetWeaponTarget(weapons[i], null);
            }
        }

        private void AssignPrimaryTarget(Body newTarget, bool countAsMissile)
        {
            bool shouldCount = countAsMissile && newTarget;
            if (targetBody == newTarget && targetBodyCountedAsMissile == shouldCount) { return; }

            if (targetBody && targetBodyCountedAsMissile)
            {
                targetBody.missilesTargetingCount = Mathf.Max(0, targetBody.missilesTargetingCount - 1);
            }

            targetBody = newTarget;
            targetBodyCountedAsMissile = shouldCount;

            if (targetBody && targetBodyCountedAsMissile)
            {
                targetBody.missilesTargetingCount++;
            }
        }

        private void SetWeaponTarget(WeaponData weapon, Body newTarget)
        {
            if (weapon == null) { return; }
            if (weapon.target == newTarget) { return; }

            if (weapon.target)
            {
                weapon.target.targetingCount = Mathf.Max(0, weapon.target.targetingCount - 1);
            }

            weapon.target = newTarget;

            if (weapon.target)
            {
                weapon.target.targetingCount++;
            }
        }

        private bool IsValidEnemyTarget(Body candidate)
        {
            if (!candidate || !body || !body.rb || !candidate.rb) { return false; }
            if (candidate == body) { return false; }
            if (candidate.faction == 0 || candidate.faction == body.faction) { return false; }
            if (candidate.type == BodyType.Celestial || candidate.type == BodyType.Bullet || candidate.type == BodyType.Temporary) { return false; }

            var rel = candidate.rb.position - body.rb.position;
            if (rel.sqrMagnitude > PhysicsManager.physicsRange * PhysicsManager.physicsRange) { return false; }

            return true;
        }

        private bool IsValidHullTarget(Body candidate)
        {
            return IsValidEnemyTarget(candidate) && candidate.type == BodyType.Vessel;
        }

        private bool IsValidHullTargetForFaction(Body candidate, int friendlyFaction)
        {
            if (!candidate || !candidate.rb) { return false; }
            if (candidate.type != BodyType.Vessel) { return false; }
            if (candidate.faction == 0 || candidate.faction == friendlyFaction) { return false; }
            return true;
        }

        private Body SelectBestHullTarget(List<Body> candidates, FleetState fleet)
        {
            Body bestTarget = null;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < candidates.Count; i++)
            {
                var enemy = candidates[i];
                if (!IsValidHullTarget(enemy)) { continue; }

                int assignmentCount = 0;
                if (fleet != null)
                {
                    fleet.assignmentCounts.TryGetValue(enemy, out assignmentCount);
                }

                float score = ComputeTargetUtility(enemy, null, assignmentCount);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = enemy;
                }
            }

            return bestTarget;
        }

        private float ComputeTargetUtility(Body enemy, WeaponData weaponContext, int assignmentCount)
        {
            if (!IsValidEnemyTarget(enemy)) { return float.NegativeInfinity; }

            float killProbability = ComputeKillProbabilityScore(enemy, weaponContext, assignmentCount);
            float targetValue = EstimateTargetValue(enemy);
            float selfRiskPenalty = Mathf.Clamp01((body.targetingCount + (body.missilesTargetingCount * 1.5f)) / 6f) * 0.25f;

            return (killProbability * (1f + (targetValueWeight * targetValue))) - selfRiskPenalty;
        }

        private float ComputeKillProbabilityScore(Body enemy, WeaponData weaponContext, int assignmentCount)
        {
            Vector3 relativePosition = enemy.rb.position - body.rb.position;
            Vector3 relativeVelocity = enemy.rb.velocity - body.rb.velocity;

            float distance = relativePosition.magnitude;
            float rangeNorm = distance / Mathf.Max(1f, effectiveRange);

            float timeToEngage;
            float horizon;

            if (weaponContext != null && weaponContext.gun != null)
            {
                float muzzle = Mathf.Max(1f, weaponContext.gun.muzzleVelocity);
                timeToEngage = distance / muzzle;
                horizon = Mathf.Max(1f, PhysicsManager.physicsRange / muzzle);
            }
            else
            {
                float closeSpeed = Mathf.Max(1f, Mathf.Max(closingSpeed, mover ? mover.maxAcceleration : 0f));
                timeToEngage = distance / closeSpeed;
                horizon = 30f;
            }

            float timeScore = 1f - Mathf.Clamp01(timeToEngage / horizon);

            float closure = 0.5f;
            if (relativeVelocity.sqrMagnitude > 1e-6f && relativePosition.sqrMagnitude > 1e-6f)
            {
                float closeDot = -Vector3.Dot(relativeVelocity.normalized, relativePosition.normalized);
                closure = Mathf.Clamp01((closeDot + 1f) * 0.5f);
            }

            float vulnerability = GetVulnerabilityScore(enemy);
            float exposure = Mathf.Clamp01((enemy.targetingCount * 0.25f) + (enemy.missilesTargetingCount * 0.35f));
            float threat = EstimateThreatValue(enemy);

            float overkill = Mathf.Clamp01(assignmentCount / 3f);
            float distancePenalty = Mathf.Clamp01(Mathf.Max(0f, rangeNorm - 1f));

            float weighted =
                (scoreTimeWeight * timeScore) +
                (scoreClosureWeight * closure) +
                (scoreVulnerabilityWeight * vulnerability) +
                (scoreExposureWeight * exposure) +
                (scoreThreatWeight * threat);

            float norm = Mathf.Max(1e-3f, scoreTimeWeight + scoreClosureWeight + scoreVulnerabilityWeight + scoreExposureWeight + scoreThreatWeight);
            float score = weighted / norm;

            score -= scoreOverkillPenalty * overkill;
            score -= scoreDistancePenalty * distancePenalty;

            if (weaponContext != null && GetWeaponKind(weaponContext) == WeaponKind.Missile && enemy.type == BodyType.Missile)
            {
                score *= 0.2f;
            }

            return Mathf.Clamp01(score);
        }

        private float GetVulnerabilityScore(Body enemy)
        {
            if (enemy.TryGetComponent<Damageable>(out var damageable) && damageable.MaxHealth > 0)
            {
                float healthRatio = Mathf.Clamp01(damageable.Health / (float)damageable.MaxHealth);
                return 1f - healthRatio;
            }

            return 0.5f;
        }

        private float EstimateThreatValue(Body enemy)
        {
            if (enemy.type == BodyType.Missile)
            {
                return 0.55f;
            }

            if (!enemy.TryGetComponent<Vessel>(out var enemyVessel))
            {
                return 0.2f;
            }

            enemyVessel.CacheWeaponKinds();

            int gunCount = 0;
            int missileCount = 0;
            if (enemyVessel.weapons != null)
            {
                for (int i = 0; i < enemyVessel.weapons.Length; i++)
                {
                    var weapon = enemyVessel.weapons[i];
                    if (weapon == null || !weapon.gun) { continue; }
                    gunCount++;
                    if (enemyVessel.GetWeaponKind(weapon) == WeaponKind.Missile) { missileCount++; }
                }
            }

            float threat = (gunCount * 0.15f) + (missileCount * 0.25f);
            return Mathf.Clamp01(threat);
        }

        private float EstimateTargetValue(Body enemy)
        {
            float healthValue = 0.5f;
            if (enemy.TryGetComponent<Damageable>(out var damageable) && damageable.MaxHealth > 0)
            {
                healthValue = Mathf.Clamp01(damageable.MaxHealth / 200f);
            }

            float massValue = Mathf.Clamp01((float)(enemy.bodyData.mass / 500f));
            float threatValue = EstimateThreatValue(enemy);

            return Mathf.Clamp01((healthValue * 0.5f) + (threatValue * 0.35f) + (massValue * 0.15f));
        }

        private void CacheWeaponKinds()
        {
            if (weapons == null) { return; }

            for (int i = 0; i < weapons.Length; i++)
            {
                var weapon = weapons[i];
                if (weapon == null || !weapon.gun)
                {
                    if (weapon != null) { weapon.kind = WeaponKind.Kinetic; }
                    continue;
                }

                if (weapon.kind == WeaponKind.Unknown)
                {
                    weapon.kind = ClassifyWeaponKind(weapon.gun);
                }
            }
        }

        private WeaponKind GetWeaponKind(WeaponData weapon)
        {
            if (weapon == null || !weapon.gun) { return WeaponKind.Kinetic; }
            if (weapon.kind == WeaponKind.Unknown)
            {
                weapon.kind = ClassifyWeaponKind(weapon.gun);
            }

            return weapon.kind;
        }

        private WeaponKind ClassifyWeaponKind(Gun gun)
        {
            if (!gun || !gun.bulletPrefab) { return WeaponKind.Kinetic; }

            Body projectileBody = gun.bulletPrefab.GetComponent<Body>();
            if (projectileBody && projectileBody.type == BodyType.Missile)
            {
                return WeaponKind.Missile;
            }

            return WeaponKind.Kinetic;
        }

        private void TryFireMissileWeapons()
        {
            if (control || !body || body.type != BodyType.Vessel) { return; }
            if (weapons == null || weapons.Length == 0) { return; }
            if (Time.time < nextMissileBurstTime) { return; }

            int burst = Mathf.Max(1, missileBurstSize);
            int fired = 0;

            for (int i = 0; i < weapons.Length; i++)
            {
                var weapon = weapons[i];
                if (weapon == null || !weapon.gun || !weapon.target) { continue; }
                if (GetWeaponKind(weapon) != WeaponKind.Missile) { continue; }
                if (!IsValidEnemyTarget(weapon.target)) { SetWeaponTarget(weapon, null); continue; }
                if (!weapon.gun.hasAmmo) { continue; }
                if (weapon.turret && !weapon.turret.isAimed) { continue; }

                if (missileUseSatWindowOnly && !IsTargetInSaturationWindow(weapon.target)) { continue; }

                float shotScore = ComputeTargetUtility(weapon.target, weapon, 0);
                if (shotScore < missileMinShotScore) { continue; }

                if (weapon.gun.FireSingleShot())
                {
                    fired++;
                    if (fired >= burst) { break; }
                }
            }

            if (fired > 0)
            {
                nextMissileBurstTime = Time.time + missileBurstCooldown + missilePhaseOffset;
            }
        }

        private bool IsTargetInSaturationWindow(Body candidate)
        {
            if (!candidate || !body || !body.rb) { return false; }

            float distance = Vector3.Distance(candidate.rb.position, body.rb.position);
            float minRange = effectiveRange * saturationWindowMin;
            float maxRange = effectiveRange * saturationWindowMax;

            return distance >= minRange && distance <= maxRange;
        }
        private void UpdateAIManeuver()
        {
            if (Time.time >= nextOffsetFlipTime)
            {
                nextOffsetFlipTime = Time.time + 3f + (Random.value * 3f);
                if (Random.value > 0.6f) { offsetSign *= -1f; }
            }

            Vector3 r = targetBody.rb.position - body.rb.position;
            float range = r.magnitude;

            float desiredMult = desiredRangeMultiplier;
            float commitMult = commitRangeMultiplier;
            float retreatMult = retreatRangeMultiplier;
            float farMult = farEngageMultiplier;

            if (fleetRole == AiRole.Anchor)
            {
                desiredMult *= 0.9f;
                commitMult *= 1.1f;
                retreatMult *= 0.95f;
                farMult *= 0.9f;
            }
            else if (fleetRole == AiRole.Flanker)
            {
                desiredMult *= 1.05f;
                commitMult *= 0.95f;
                retreatMult *= 1.1f;
                farMult *= 1.15f;
            }
            else
            {
                desiredMult *= 1.2f;
                commitMult *= 0.85f;
                retreatMult *= 1.2f;
                farMult *= 1.1f;
            }

            float desiredRange = effectiveRange * desiredMult;
            float commitRange = effectiveRange * commitMult;
            float retreatRange = effectiveRange * retreatMult;
            float farEngageRange = effectiveRange * farMult;

            bool missileThreat = body.missilesTargetingCount >= missileEvadeThreshold;
            bool manyEnemiesTargeting = body.targetingCount >= enemiesTargetingThreshold;

            float targetAccelMag = 0f;
            if (targetBody.bodyData.acceleration != Vector3d.zero) { targetAccelMag = (float)targetBody.bodyData.acceleration.magnitude; }
            float selfAccelProxy = Mathf.Max(mover.maxAcceleration, 1e-3f);
            float accelAdvantage = (selfAccelProxy - targetAccelMag) / selfAccelProxy;

            float commitScore =
                (0.9f * accelAdvantage) +
                (0.6f * Mathf.Clamp01((range - desiredRange) / Mathf.Max(desiredRange, 1f))) -
                (0.9f * (missileThreat ? 1f : 0f)) -
                (0.4f * (manyEnemiesTargeting ? 1f : 0f));

            bool canSwitch = Time.time >= maneuverHoldUntil;

            if (missileThreat)
            {
                if (maneuver != AiManeuver.RetreatToEngage && canSwitch)
                {
                    maneuver = AiManeuver.RetreatToEngage;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
                return;
            }

            if (range <= commitRange)
            {
                if (!canSwitch) { return; }

                if (manyEnemiesTargeting || fleetRole == AiRole.Support)
                {
                    maneuver = AiManeuver.RetreatToEngage;
                }
                else
                {
                    maneuver = AiManeuver.CloseUnderSaturation;
                }

                maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                return;
            }

            if (maneuver == AiManeuver.RetreatToEngage)
            {
                if (range >= retreatRange && commitScore >= commitScoreThreshold && canSwitch)
                {
                    maneuver = AiManeuver.OffsetIntercept;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
                return;
            }

            if (range >= farEngageRange)
            {
                if (maneuver != AiManeuver.OffsetIntercept && canSwitch)
                {
                    maneuver = AiManeuver.OffsetIntercept;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
                return;
            }

            float satMin = effectiveRange * saturationWindowMin;
            float satMax = effectiveRange * saturationWindowMax;
            if (range >= satMin && range <= satMax && (manyEnemiesTargeting || fleetRole == AiRole.Anchor))
            {
                if (maneuver != AiManeuver.CloseUnderSaturation && canSwitch)
                {
                    maneuver = AiManeuver.CloseUnderSaturation;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
            }
            else
            {
                if (maneuver != AiManeuver.Shadow && canSwitch)
                {
                    maneuver = AiManeuver.Shadow;
                    maneuverHoldUntil = Time.time + maneuverMinHoldTime;
                }
            }
        }

        private void ApplyAIManeuver()
        {
            Vector3 r = targetBody.rb.position - body.rb.position;
            float range = r.magnitude;
            Vector3 line = range > 1e-3f ? (r / range) : transform.forward;

            float offsetScale = 1f;
            if (fleetRole == AiRole.Anchor) { offsetScale = 0.75f; }
            else if (fleetRole == AiRole.Flanker) { offsetScale = 1.5f; }
            else { offsetScale = 1.1f; }

            float offsetMag = Mathf.Clamp(range * offsetFractionOfRange * offsetScale, offsetMin, offsetMax);
            Vector3 lateral = Vector3.Cross(line, transform.up).normalized * (offsetMag * offsetSign);

            switch (maneuver)
            {
                case AiManeuver.OffsetIntercept:
                    state = VesselStates.Engage;
                    mover.Engage(targetBody, lateral);
                    break;

                case AiManeuver.CloseUnderSaturation:
                    state = VesselStates.Engage;
                    Vector3 closeOffset = lateral * (fleetRole == AiRole.Anchor ? 0.2f : 0.35f);
                    mover.Engage(targetBody, closeOffset);
                    break;

                case AiManeuver.RetreatToEngage:
                    state = VesselStates.Retreat;
                    ApplyRetreatToEngage(line);
                    break;

                case AiManeuver.Shadow:
                    state = VesselStates.Idle;
                    mover.targetRotation = Quaternion.LookRotation(line, transform.up);
                    mover.translation = Vector3.zero;
                    mover.mainEngine = 0;
                    break;

                default:
                    state = VesselStates.Idle;
                    mover.translation = Vector3.zero;
                    mover.mainEngine = 0;
                    break;
            }
        }

        private void ApplyRetreatToEngage(Vector3 lineToTarget)
        {
            Vector3 dangerDirection = Vector3.zero;
            int count = 0;

            foreach (var candidate in PhysicsManager.bodies)
            {
                if (!candidate || !candidate.rb || candidate == body) { continue; }
                if (candidate.type == BodyType.Bullet || candidate.type == BodyType.Temporary) { continue; }

                Vector3 rel = candidate.rb.worldCenterOfMass - body.rb.worldCenterOfMass;

                float weight = 1f;
                if (candidate.type == BodyType.Vessel) { weight = 1f; }
                if (candidate.type == BodyType.Missile) { weight = 0.5f; }
                if (candidate.type == BodyType.Celestial) { weight = 1f; }
                if (candidate.faction == body.faction) { weight *= -1f; }

                weight /= Mathf.Max(rel.magnitude, 1f);
                dangerDirection += rel * weight;
                count++;
            }

            if (count > 0)
            {
                dangerDirection /= count;
                dangerDirection.Normalize();
            }
            else
            {
                dangerDirection = -lineToTarget;
            }

            Vector3 retreatDir = (-lineToTarget + (-dangerDirection)).normalized;
            mover.targetRotation = Quaternion.LookRotation(retreatDir, transform.up);

            float angle = Quaternion.Angle(mover.targetRotation, body.rb.rotation);
            if (angle < 12f)
            {
                mover.translation = Vector3.forward;
                mover.mainEngine = (body.targetingCount >= enemiesTargetingThreshold) ? 2 : 1;
            }
            else
            {
                mover.translation = Vector3.zero;
                mover.mainEngine = 0;
            }
        }

        private void MissileScoreEvaluation()
        {
            if (enemies.Count == 0) { return; }

            Body bestTarget = null;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (!enemy || enemy.type != BodyType.Vessel) { continue; }
                if (!IsValidEnemyTarget(enemy)) { continue; }

                float score = ComputeTargetUtility(enemy, null, enemy.missilesTargetingCount);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = enemy;
                }
            }

            if (bestTarget && bestScore > 0.35f)
            {
                AssignPrimaryTarget(bestTarget, true);
            }
            else
            {
                AssignPrimaryTarget(null, false);
            }
        }

        private void WeaponScoreEvaluation()
        {
            if (weapons == null || weapons.Length == 0 || enemies.Count == 0 || !body) { return; }

            var fleet = GetFleetState(body.faction, false);

            for (int w = 0; w < weapons.Length; w++)
            {
                var weapon = weapons[w];
                if (weapon == null || !weapon.gun) { continue; }

                int bestIndex = -1;
                float bestScore = float.NegativeInfinity;

                for (int i = 0; i < enemies.Count; i++)
                {
                    var enemy = enemies[i];
                    if (!IsValidEnemyTarget(enemy)) { continue; }

                    int assignmentCount = 0;
                    if (fleet != null)
                    {
                        fleet.assignmentCounts.TryGetValue(enemy, out assignmentCount);
                    }

                    float score = ComputeTargetUtility(enemy, weapon, assignmentCount);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestIndex = i;
                    }
                }

                float minScore = GetWeaponKind(weapon) == WeaponKind.Missile ? missileMinShotScore * 0.75f : 0.25f;
                if (bestIndex >= 0 && bestScore >= minScore)
                {
                    SetWeaponTarget(weapon, enemies[bestIndex]);
                }
                else
                {
                    SetWeaponTarget(weapon, null);
                }
            }
        }

        private void MovementInputs()
        {
            if (!mover || !cameraTransform) { return; }

            if (Input.GetKey(KeyCode.Mouse1))
            {
                if (retrograde)
                {
                    mover.targetRotation = Quaternion.LookRotation(cameraTransform.TransformDirection(Vector3.back), cameraTransform.up);
                }
                else
                {
                    mover.targetRotation = cameraTransform.rotation;
                }

                if (PhysicsManager.timeScaleIndex != 1)
                {
                    PhysicsManager.timeScaleIndex = 1;
                    PhysicsManager.timeScale = PhysicsManager.timeScales[1];
                }
            }

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                if (!isHolding)
                {
                    if (mover.mainEngine == 1) { mover.mainEngine = 0; }
                    else { mover.mainEngine = 1; }
                }
            }

            if (Input.GetKey(KeyCode.LeftShift))
            {
                holdTimer += Time.deltaTime;
                if (holdTimer >= holdTime && !isHolding)
                {
                    isHolding = true;
                    mover.mainEngine = 2;
                }
            }

            if (Input.GetKeyUp(KeyCode.LeftShift))
            {
                if (isHolding)
                {
                    holdTimer = 0f;
                    isHolding = false;
                    mover.mainEngine = 0;
                }
            }

            bool wKey = Input.GetKey(KeyCode.W);
            bool sKey = Input.GetKey(KeyCode.S);

            if (wKey)
            {
                mover.translation.z = 1;
                if (Input.GetKeyDown(KeyCode.W))
                {
                    if ((Time.time - lastTapTime) < tapSpeed)
                    {
                        retrograde = false;
                    }
                    lastTapTime = Time.time;
                }
            }
            if (sKey)
            {
                mover.translation.z = -1;
                if (Input.GetKeyDown(KeyCode.S))
                {
                    if ((Time.time - lastTapTime) < tapSpeed)
                    {
                        retrograde = true;
                    }
                    lastTapTime = Time.time;
                }
            }
            if ((!wKey && !sKey) || (wKey && sKey))
            {
                mover.translation.z = 0;
            }

            bool dKey = Input.GetKey(KeyCode.D);
            bool aKey = Input.GetKey(KeyCode.A);

            if (dKey)
            {
                mover.translation.x = 1;
            }
            if (aKey)
            {
                mover.translation.x = -1;
            }
            if ((!dKey && !aKey) || (dKey && aKey))
            {
                mover.translation.x = 0;
            }

            bool rKey = Input.GetKey(KeyCode.R);
            bool fKey = Input.GetKey(KeyCode.F);

            if (rKey)
            {
                mover.translation.y = 1;
            }
            if (fKey)
            {
                mover.translation.y = -1;
            }
            if ((!rKey && !fKey) || (rKey && fKey))
            {
                mover.translation.y = 0;
            }
        }

        [System.Serializable]
        private class WeaponData
        {
            public Body target;
            public Gun gun;
            public Turret turret;
            [System.NonSerialized] public WeaponKind kind = WeaponKind.Unknown;
        }
    }
}
