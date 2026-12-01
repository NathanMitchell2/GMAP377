using System.Collections;
using UnityEngine;
using FMODUnity;

public class OrbWeaverAttackState : IState
{
    private const string PounceSound = "event:/Spider/Bite";

    private Vector3 retreatTarget;
    private float originalSpeed;

    public void Enter(EnemyAI enemy)
    {
        originalSpeed = enemy.agent.speed;
        enemy.agent.updateRotation = false;
        enemy.ChangeStateCoroutine(AttackSequence(enemy));
    }

    public void Update(EnemyAI enemy)
    {
        // Keep facing the player during the post-pounce retreat
        if (retreatTarget != Vector3.zero)
        {
            Vector3 lookAt = enemy.player.position;
            lookAt.y = enemy.transform.position.y;
            enemy.transform.LookAt(lookAt);
        }
    }

    public void Exit(EnemyAI enemy)
    {
        enemy.agent.speed = originalSpeed;
        enemy.agent.updateRotation = true;
        retreatTarget = Vector3.zero;
        if (enemy.agent.enabled && enemy.agent.isOnNavMesh) enemy.agent.isStopped = false;
    }

    public void CheckTransitions(EnemyAI enemy, bool playerInSight, bool playerInAttack, float dist)
    {
        // Transitions are handled by the coroutine
    }

    private IEnumerator AttackSequence(EnemyAI enemy)
    {
        yield return new WaitForSeconds(0.3f); // wind-up

        // Physics-driven pounce jump
        enemy.isCharging     = true;
        enemy.agent.enabled  = false;
        enemy.rb.isKinematic = false;

        Vector3 start = enemy.transform.position;
        Vector3 end   = enemy.player.position + Vector3.up * 1.2f;
        enemy.rb.linearVelocity = CalculateParabolicJump(start, end, 0.8f);

        RuntimeManager.PlayOneShot(PounceSound, Camera.main.transform.position);
        yield return new WaitForSeconds(0.8f);

        enemy.isCharging = false;

        // Restore physics and agent
        enemy.rb.linearVelocity  = Vector3.zero;
        enemy.rb.angularVelocity = Vector3.zero;
        enemy.rb.isKinematic     = true;
        enemy.RestoreAgent();

        enemy.webStack = 0;

        // Retreat away from the player
        Vector3 retreatDir = (enemy.transform.position - enemy.player.position).normalized;
        retreatTarget = enemy.transform.position + retreatDir * enemy.data.retreatRange;
        if (enemy.agent.enabled && enemy.agent.isOnNavMesh) enemy.agent.isStopped = false;
        enemy.SafeSetDestination(retreatTarget);

        float retreatTimeout = 3f;
        while (retreatTimeout > 0f && enemy.agent.enabled && enemy.agent.isOnNavMesh &&
               (enemy.agent.pathPending || enemy.agent.remainingDistance > enemy.agent.stoppingDistance))
        {
            retreatTimeout -= Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(0.1f);
        enemy.ChangeState(new OrbWeaverAgroState());
    }

    /// Calculates the initial velocity for a parabolic jump from
    /// <paramref name="start"/> to <paramref name="end"/> over <paramref name="duration"/> seconds.
    private Vector3 CalculateParabolicJump(Vector3 start, Vector3 end, float duration)
    {
        Vector3 disp  = end - start;
        Vector3 horiz = new Vector3(disp.x, 0, disp.z);
        float   vy    = (disp.y + 0.5f * Mathf.Abs(Physics.gravity.y) * duration * duration) / duration;
        return horiz / duration + Vector3.up * vy;
    }
}
