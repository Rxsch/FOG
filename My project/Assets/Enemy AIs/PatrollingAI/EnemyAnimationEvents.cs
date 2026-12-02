using UnityEngine;

/// <summary>
/// Only needed if the Animator is on a CHILD object (e.g. the imported model) instead of
/// the same object as PatrolEnemyAI. Put this on the object with the Animator.
/// Animation Events look for functions on that object, so this passes them up to the AI.
/// </summary>
public class EnemyAnimationEvents : MonoBehaviour
{
    PatrolEnemyAI ai;

    void Awake()
    {
        ai = GetComponentInParent<PatrolEnemyAI>();
    }

    public void DealHit()         { if (ai != null) ai.DealHit(); }
    public void EndAttack()       { if (ai != null) ai.EndAttack(); }
    public void PlayAttackSound() { if (ai != null) ai.PlayAttackSound(); }
}
