using UnityEngine;

namespace SpriteGeneration.Core
{
    /// <summary>
    /// Pins feet to the ground during Animator IK evaluation.
    /// Must be on the same GameObject as the Animator.
    /// </summary>
    public class FootIKPinner : MonoBehaviour
    {
        [Range(0f, 1f)] public float ikWeight = 1f;
        public float groundY;

        private Animator animator;

        private void Awake()
        {
            animator = GetComponent<Animator>();
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator == null || ikWeight <= 0f)
                return;

            // Left foot
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, ikWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, ikWeight);
            Vector3 leftPos = animator.GetIKPosition(AvatarIKGoal.LeftFoot);
            leftPos.y = Mathf.Max(leftPos.y, groundY);
            animator.SetIKPosition(AvatarIKGoal.LeftFoot, leftPos);

            // Right foot
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, ikWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, ikWeight);
            Vector3 rightPos = animator.GetIKPosition(AvatarIKGoal.RightFoot);
            rightPos.y = Mathf.Max(rightPos.y, groundY);
            animator.SetIKPosition(AvatarIKGoal.RightFoot, rightPos);
        }
    }
}
