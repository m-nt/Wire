using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Wire;

namespace Wire.Examples {
    public readonly struct MovementState {
        public readonly bool isGrounded;
        public readonly Vector3 velocity;
        public MovementState(bool isGrounded, Vector3 velocity) {
            this.velocity = velocity;
            this.isGrounded = isGrounded;
        }
    }
    public class PlayerController : MonoBehaviour, IOutput<MovementState> {
        [SerializeField] private CharacterController controller;
        [SerializeField] private InputActionReference inputMove, inputJump;
        [SerializeField] private float jumpHeight, moveSpeed, gravity;
        private bool jumpPressed => inputJump.action.WasPressedThisFrame();
        private float verticalVelocity;

        void OnEnable()
        {
            inputMove.action.Enable();
            inputJump.action.Enable();
        }
        void OnDisable()
        {
            inputMove.action.Disable();
            inputJump.action.Disable();
        }

        // Update is called once per frame
        void Update()
        {
            float horizontal = inputMove.action.ReadValue<Vector2>().x;

            Vector2 movement = transform.right * horizontal * moveSpeed;

            if (controller.isGrounded && verticalVelocity < 0) verticalVelocity = -2f;

            if (controller.isGrounded && jumpPressed)
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

            verticalVelocity += gravity * Time.deltaTime;

            movement.y = verticalVelocity;
            controller.Move(movement * Time.deltaTime);
        }

        public MovementState Read() {
            return new(controller.isGrounded, controller.velocity);
        }
        void OnTriggerEnter(Collider other)
        {
            if (other.name == "HAZARD")
            {
                GetComponent<Health>().Send(new(10));
            }
        }
    }
}