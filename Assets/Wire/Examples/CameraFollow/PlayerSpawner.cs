using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Wire.Examples {

    public class PlayerSpawner : MonoBehaviour {
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private InputActionReference inputAction;
        private GameObject playerHolder;
        void OnEnable() {
            if (inputAction == null) return;
            inputAction.action.Enable();
            inputAction.action.performed += OnAction;
        }
        void OnDisable() {
            if (inputAction == null) return;
            inputAction.action.Disable();
            inputAction.action.performed -= OnAction;
        }
        private void OnAction(InputAction.CallbackContext context) {
            if (playerHolder) {
                Destroy(playerHolder);
                return;
            }
            playerHolder = Instantiate(playerPrefab);
        }
    }
}