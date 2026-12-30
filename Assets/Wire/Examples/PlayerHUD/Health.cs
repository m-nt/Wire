using System;
using UnityEngine;
using UnityEngine.Assemblies;
using Wire;

namespace Wire.Examples {
    public readonly struct DamageRequest {
        public readonly float amount;
        public DamageRequest(float amount) {
            this.amount = amount;
        }
    }
    public readonly struct HealthStatus {
        public readonly float Current,Max;
        public HealthStatus(float current,float max) {
            Current = current;
            Max = max;
        }
    }
    public enum DamageResult {applied,dead}
    public class Health : MonoBehaviour, IObservableOutput<HealthStatus>, IInput<DamageRequest, DamageResult> {
        [SerializeField] private float maxHealth;
        private float currentHealth;

        public event Action<HealthStatus> Raised;
        void Awake()
        {
            currentHealth = maxHealth;
        }

        // ApplyDamage
        public DamageResult Send(DamageRequest request) {
            float res = currentHealth - request.amount;
            if (res <= 0) {
                res = 0;
            }
            currentHealth = res;

            Raised?.Invoke(new(currentHealth, maxHealth));

            if (currentHealth == 0) return DamageResult.dead;
            return DamageResult.applied;
        }
        HealthStatus IOutput<HealthStatus>.Read() {
            return new(currentHealth, maxHealth);
        }
    }
}