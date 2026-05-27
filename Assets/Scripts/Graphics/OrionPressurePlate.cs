using UnityEngine;

namespace Decel
{
    public class OrionPressurePlate : MonoBehaviour
    {
        [SerializeField]
        private Transform[] movingTransforms;

        [SerializeField]
        private Vector3 localAxis = Vector3.forward;

        [SerializeField]
        [Min(0f)]
        private float travelDistance = 1f;

        [SerializeField]
        [Min(0f)]
        private float springStrength = 120f;

        [SerializeField]
        [Min(0f)]
        private float damping = 18f;

        [SerializeField]
        private ThrusterEffect thrusterEffect;

        private Transform[] targets = new Transform[0];

        private float currentOffset;

        private float currentVelocity;

        private float appliedOffset;

        private float latchedThrottle;

        private bool pulseRunning;

        private void Awake()
        {
            if ((Object)(object)thrusterEffect == (Object)null)
            {
                thrusterEffect = GetComponent<ThrusterEffect>() ?? GetComponentInParent<ThrusterEffect>();
            }

            Transform[] array = movingTransforms;
            if (array == null)
            {
                array = new Transform[0];
            }

            int num = 0;
            for (int i = 0; i < array.Length; i++)
            {
                if ((Object)(object)array[i] != (Object)null && (Object)(object)array[i] != (Object)(object)transform)
                {
                    num++;
                }
            }

            targets = new Transform[num];
            int num2 = 0;
            foreach (Transform val in array)
            {
                if (!((Object)(object)val == (Object)null) && !((Object)(object)val == (Object)(object)transform))
                {
                    targets[num2++] = val;
                }
            }
        }

        private void Update()
        {
            if (targets.Length == 0)
            {
                return;
            }

            float num = (PhysicsManager.Instance != null) ? PhysicsManager.deltaTime : Time.deltaTime;
            if (num <= 0f)
            {
                return;
            }

            float num2 = 0f;
            if ((Object)(object)thrusterEffect != (Object)null)
            {
                float num3 = Mathf.Clamp01(thrusterEffect.throttle);
                if (!thrusterEffect.UsesPulse)
                {
                    pulseRunning = false;
                    latchedThrottle = num3;
                    num2 = travelDistance * num3;
                }
                else
                {
                    if (num3 > 0f)
                    {
                        latchedThrottle = num3;
                    }

                    float pulsePeriod = thrusterEffect.PulsePeriod;
                    float num4 = Mathf.Clamp01(thrusterEffect.PulseDutyCycle);
                    bool flag = pulsePeriod > 0f && num4 > 0f && thrusterEffect.IsPulseOn();
                    if (flag && (num3 > 0f || pulseRunning))
                    {
                        pulseRunning = true;
                    }
                    else if (!flag)
                    {
                        pulseRunning = false;
                    }

                    if (pulseRunning)
                    {
                        num2 = EvaluatePulseOffset(thrusterEffect, latchedThrottle);
                    }
                }
            }
            else
            {
                pulseRunning = false;
            }

            currentVelocity += ((num2 - currentOffset) * springStrength - currentVelocity * damping) * num;
            currentOffset += currentVelocity * num;
            if ((Object)(object)thrusterEffect == (Object)null && Mathf.Abs(currentOffset) < 0.0001f && Mathf.Abs(currentVelocity) < 0.0001f)
            {
                currentOffset = 0f;
                currentVelocity = 0f;
            }

            float num5 = currentOffset - appliedOffset;
            if (Mathf.Abs(num5) <= Mathf.Epsilon)
            {
                appliedOffset = currentOffset;
                return;
            }

            Vector3 val2 = ((localAxis.sqrMagnitude <= Mathf.Epsilon) ? Vector3.forward : localAxis.normalized);
            Vector3 val3 = transform.TransformDirection(val2) * num5;
            for (int i = 0; i < targets.Length; i++)
            {
                Transform val4 = targets[i];
                if (!((Object)(object)val4 == (Object)null))
                {
                    val4.position += val3;
                }
            }

            appliedOffset = currentOffset;
        }

        private float EvaluatePulseOffset(ThrusterEffect effect, float throttle)
        {
            float num = Mathf.Clamp01(throttle);
            if (num <= 0f)
            {
                return 0f;
            }

            float num2 = Mathf.Max(0.01f, effect.PulsePeriod);
            float num3 = Mathf.Clamp01(effect.PulseDutyCycle);
            if (num3 <= 0f)
            {
                return 0f;
            }

            if (num3 >= 1f)
            {
                return travelDistance * num;
            }

            float pulsePhase = effect.GetPulsePhase();
            float num4 = num2 * num3;
            if (pulsePhase < num4)
            {
                float t = Mathf.Clamp01(pulsePhase / num4);
                return travelDistance * num * Mathf.SmoothStep(0f, 1f, t);
            }

            float num5 = num2 - num4;
            if (num5 <= 0f)
            {
                return 0f;
            }

            float t2 = Mathf.Clamp01((pulsePhase - num4) / num5);
            return travelDistance * num * Mathf.SmoothStep(1f, 0f, t2);
        }
    }
}
