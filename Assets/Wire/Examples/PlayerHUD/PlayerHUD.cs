using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Wire.Examples {
    public class PlayerHUD : MonoBehaviour {
        [SerializeField] private WireRole playerMovement;
        [SerializeField] private WireRole playerHealth;
        [SerializeField] private Image healthStatus;
        [SerializeField] private TextMeshProUGUI movement;
        private Wire<IOutput<MovementState>> playerMovementWire;
        private Wire<IObservableOutput<HealthStatus>> playerHealthWire;

        void Awake() {
            playerMovementWire = WireScope.Instance.Select<IOutput<MovementState>>(playerMovement);
            playerHealthWire = WireScope.Instance.Select<IObservableOutput<HealthStatus>>(playerHealth);
            playerHealthWire.Observe(OnHealth);
        }
        void Update()
        {
            if (playerMovementWire.TryRead(out var movementState)) {
                if (!movementState.isGrounded) movement.text = "Jumped - ";
                else movement.text = "Ground - ";
                switch (movementState.velocity.x) {
                    case <0:
                        movement.text += "left";
                        break;
                    case >0:
                        movement.text += "right";
                        break;
                    default:
                        break;
                }
            } else
            {
                movement.text = "";
            }
            
        }

        private void OnMove(MovementState state) {
            
        }

        private void OnHealth(HealthStatus status) {
            healthStatus.fillAmount = status.Current / status.Max;
        }
    }
}