using UnityEngine;
using UnityEngine.AI;

public class RetreatState : IState
{
    private const float MaxRetreatTime = 5f;

    private Vector3 retreatPosition;
    private float originalSpeed;
    private float retreatTimer;

    public void Enter(EnemyAI enemy)
    {
        enemy.isInCombat = false;
        retreatTimer = 0f;
        originalSpeed = enemy.agent.speed;
        retreatPosition = CalculateRetreatPosition(enemy);
        enemy.agent.speed = originalSpeed * 1.5f;
        enemy.SafeSetDestination(retreatPosition);
    }

    public void Update(EnemyAI enemy)
    {
        retreatTimer += Time.deltaTime;

        float distanceToPlayer   = Vector3.Distance(enemy.transform.position, enemy.player.position);
        float distanceToRetreat  = Vector3.Distance(enemy.transform.position, retreatPosition);
        bool  recovered          = enemy.stamina >= enemy.data.staminaDrainPerCharge;

        if (retreatTimer > MaxRetreatTime && recovered)
        {
            if (enemy.playerInAttackRange && enemy.attackCooldown <= 0f)
                enemy.ChangeState(new TransitionState(0.5f, enemy.GetAttackState()));
            else if (enemy.data.enemyType == EnemyType.OrbWeaver)
                enemy.ChangeState(new TransitionState(0.5f, new OrbWeaverAgroState()));
            else
                enemy.ChangeState(new TransitionState(0.5f, new ChaseState()));
            return;
        }

        // Keep retreating if not far enough yet
        if (distanceToRetreat < 1f && distanceToPlayer < enemy.data.retreatRange + 2f)
        {
            retreatPosition = CalculateRetreatPosition(enemy);
            enemy.SafeSetDestination(retreatPosition);
            return;
        }

        // Transition once fully recovered and safely distanced
        if (distanceToPlayer >= enemy.data.retreatRange + 2f && recovered)
        {
            if (enemy.playerInAttackRange && enemy.attackCooldown <= 0f)
                enemy.ChangeState(new TransitionState(0.5f, enemy.GetAttackState()));
            else
                enemy.ChangeState(new TransitionState(0.5f, new PatrolState()));
        }
    }

    public void Exit(EnemyAI enemy) { enemy.agent.speed = originalSpeed; }

    public void CheckTransitions(EnemyAI enemy, bool playerInSightRange, bool playerInAttackRange, float distance) { }

    private Vector3 CalculateRetreatPosition(EnemyAI enemy)
    {
        Vector3 direction   = (enemy.transform.position - enemy.player.position).normalized;
        float safeDistance  = Mathf.Max(enemy.data.retreatRange + 3f, 10f);
        Vector3 desired     = enemy.transform.position + direction * safeDistance;

        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, safeDistance, NavMesh.AllAreas))
            return hit.position;
        return desired;
    }
}
