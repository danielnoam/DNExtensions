using System;
using DNExtensions.Systems.ControllerRumble;
using DNExtensions.Utilities;
using DNExtensions.Utilities.AutoGet;
using DNExtensions.Utilities.Button;
using Unity.Cinemachine;
using UnityEngine;

namespace DNExtensions.Systems.FirstPersonController
{
    /// <summary>
    /// FPC Manager. All FPC systems are referenced here for easy access.
    /// </summary>
    [SelectionBase]
    [DisallowMultipleComponent]
    [AddComponentMenu("DNExtensions/FPC Manager")]
    public class FpcManager : MonoBehaviour
    {
        public enum LocomotionMode
        {
            Standard,
            Momentum,
            Custom
        }

        [Header("Locomotion")]
        [Tooltip("Which locomotion component the player uses, changing this swaps the component. Custom keeps your own FPCLocomotionBase component, which has to be added by hand")]
        [SerializeField] private LocomotionMode locomotionMode = LocomotionMode.Standard;

        [Header("References")]
        [SerializeField, AutoGetSelf] private FPCInput fpcInput;
        [SerializeField, AutoGetSelf] private FPCLocomotionBase fpcLocomotion;
        [SerializeField, AutoGetSelf] private FPCInteraction fpcInteraction;
        [SerializeField, AutoGetSelf] private FPCCamera fpcCamera;
        [SerializeField, AutoGetSelf] private FPCEffects fpcEffects;
        [SerializeField, AutoGetSelf] private FPCRigidBodyPush fpcRigidBodyPush;
        [SerializeField, AutoGetSelf] private CharacterController characterController;
        [SerializeField, AutoGetSelf] private ControllerRumbleSource controllerRumbleSource;
        [SerializeField, AutoGetSelf] private CinemachineImpulseSource cinemachineImpulseSource;

        public FPCInput FpcInput => fpcInput;
        public FPCLocomotionBase FpcLocomotion => fpcLocomotion;
        public FPCEffects FpcEffects => fpcEffects;
        public FPCInteraction FpcInteraction => fpcInteraction;
        public FPCCamera FpcCamera => fpcCamera;
        public FPCRigidBodyPush FpcRigidBodyPush => fpcRigidBodyPush;
        public CharacterController CharacterController => characterController;
        public ControllerRumbleSource ControllerRumbleSource => controllerRumbleSource;
        public CinemachineImpulseSource CinemachineImpulseSource => cinemachineImpulseSource;
        public LocomotionMode CurrentLocomotionMode => locomotionMode;

        public event Action<FPCLocomotionBase> OnLocomotionChanged;

        private void OnValidate()
        {
            AutoGetSystem.Process(this);
            RefreshLocomotionMode();
        }

        /// <summary>
        /// Swaps the locomotion component for the one matching the given mode, carrying the current velocity over.
        /// Custom uses your own component, which has to be on the player already.
        /// </summary>
        public FPCLocomotionBase SetLocomotionMode(LocomotionMode mode)
        {
            locomotionMode = mode;
            return ApplyLocomotionMode();
        }

        private FPCLocomotionBase ApplyLocomotionMode()
        {
            FPCLocomotionBase wantedLocomotion = FindWantedLocomotion();

            if (!wantedLocomotion && locomotionMode == LocomotionMode.Custom)
            {
                Debug.LogError("Custom locomotion mode needs your own FPCLocomotionBase component on the player.", this);
                return fpcLocomotion;
            }

            Vector3 velocity = Vector3.zero;
            bool hasVelocityToCarry = false;

            foreach (FPCLocomotionBase locomotion in GetComponents<FPCLocomotionBase>())
            {
                if (locomotion == wantedLocomotion) continue;

                velocity = locomotion.Velocity;
                hasVelocityToCarry = true;
                locomotion.enabled = false;
                DestroyLocomotion(locomotion);
            }

            if (!wantedLocomotion)
            {
                wantedLocomotion = (FPCLocomotionBase)gameObject.AddComponent(GetLocomotionType(locomotionMode));
            }

            if (hasVelocityToCarry)
            {
                wantedLocomotion.SetVelocity(velocity);
            }

            if (fpcLocomotion == wantedLocomotion) return wantedLocomotion;

            fpcLocomotion = wantedLocomotion;
            OnLocomotionChanged?.Invoke(wantedLocomotion);
            return wantedLocomotion;
        }

        private bool IsLocomotionModeApplied()
        {
            FPCLocomotionBase wantedLocomotion = FindWantedLocomotion();

            // Until a custom component is added there is nothing to swap to, so the current one stays.
            if (!wantedLocomotion) return locomotionMode == LocomotionMode.Custom;

            return wantedLocomotion == fpcLocomotion && GetComponents<FPCLocomotionBase>().Length == 1;
        }

        private FPCLocomotionBase FindWantedLocomotion()
        {
            foreach (FPCLocomotionBase locomotion in GetComponents<FPCLocomotionBase>())
            {
                if (IsWantedType(locomotion.GetType())) return locomotion;
            }

            return null;
        }

        private bool IsWantedType(Type type)
        {
            if (locomotionMode != LocomotionMode.Custom) return type == GetLocomotionType(locomotionMode);

            return type != typeof(FPCStandardLocomotion) && type != typeof(FPCMomentumLocomotion);
        }

        private static Type GetLocomotionType(LocomotionMode mode)
        {
            return mode switch
            {
                LocomotionMode.Momentum => typeof(FPCMomentumLocomotion),
                _ => typeof(FPCStandardLocomotion)
            };
        }

        private void DestroyLocomotion(FPCLocomotionBase locomotion)
        {
            if (Application.isPlaying)
            {
                Destroy(locomotion);
                return;
            }

            DestroyImmediate(locomotion, true);
        }

        private void RefreshLocomotionMode()
        {
            if (IsLocomotionModeApplied()) return;

            if (Application.isPlaying)
            {
                ApplyLocomotionMode();
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (!this || IsLocomotionModeApplied()) return;

                ApplyLocomotionMode();
                UnityEditor.EditorUtility.SetDirty(gameObject);
            };
#endif
        }

        /// <summary>
        /// Moves the rig so the character collider sits on the transform origin instead of around it, keeping
        /// everything in the same world position. Crouching resizes the collider around its feet, which only
        /// holds the player still when the collider is anchored there.
        /// </summary>
        [Button(ButtonPlayMode.OnlyWhenNotPlaying, "Anchor Collider To Feet")]
        private void AnchorColliderToFeet()
        {
            if (!characterController)
            {
                Debug.LogError("There is no CharacterController to anchor.", this);
                return;
            }

            float footOffset = characterController.center.y - characterController.height / 2f;

            if (Mathf.Approximately(footOffset, 0f)) return;

#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(transform, "Anchor Collider To Feet");
            UnityEditor.Undo.RecordObject(characterController, "Anchor Collider To Feet");
            foreach (Transform child in transform)
            {
                UnityEditor.Undo.RecordObject(child, "Anchor Collider To Feet");
            }
#endif

            transform.position += Vector3.up * footOffset;

            foreach (Transform child in transform)
            {
                child.localPosition -= Vector3.up * footOffset;
            }

            characterController.center = new Vector3(characterController.center.x, characterController.height / 2f, characterController.center.z);
        }

        [Button(ButtonPlayMode.OnlyWhenNotPlaying)]
        private void ValidateMissingComponents()
        {
            if (!fpcInput) fpcInput = this.GetOrAddComponent<FPCInput>();
            if (!fpcInteraction) fpcInteraction = this.GetOrAddComponent<FPCInteraction>();
            if (!fpcCamera) fpcCamera = this.GetOrAddComponent<FPCCamera>();
            if (!fpcEffects) fpcEffects = this.GetOrAddComponent<FPCEffects>();
            if (!fpcRigidBodyPush) fpcRigidBodyPush = this.GetOrAddComponent<FPCRigidBodyPush>();
            if (!characterController) characterController = this.GetOrAddComponent<CharacterController>();
            if (!controllerRumbleSource) controllerRumbleSource = this.GetOrAddComponent<ControllerRumbleSource>();
            if (!cinemachineImpulseSource) cinemachineImpulseSource = this.GetOrAddComponent<CinemachineImpulseSource>();
            ApplyLocomotionMode();
        }
    }
}
