using UnityEngine;

public class SwarmSoldier : MonoBehaviour
{
    private EnemyAI _leader;
    private bool _charging;
    private float _chargeTimer;
    private float _chargeUpTime;
    private bool _diving;
    private Vector3 _diveTarget;

    private Vector3 _smoothVel;

    public bool CanHoldFormation => !_charging && !_diving;
    public bool CanDive => !_charging && !_diving;

    public void Bind(EnemyAI leader)
    {
        _leader = leader;

        if (TryGetComponent<Rigidbody>(out var rb))
        {
            rb.isKinematic = true;
            rb.useGravity = false;
#if UNITY_2022_3_OR_NEWER
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
#else
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
#endif
        }
    }

    public void MoveTo(Vector3 worldPos, float smoothTime, float maxSpeed)
    {
        transform.position = Vector3.SmoothDamp(
            transform.position,
            worldPos,
            ref _smoothVel,
            Mathf.Max(0.01f, smoothTime),
            maxSpeed,
            Time.deltaTime
        );
    }

    public void FaceTravel(Vector3 queenPos)
    {
        Vector3 dir = _smoothVel; dir.y = 0f;
        if (dir.sqrMagnitude < 0.25f)
        {
            dir = queenPos - transform.position; dir.y = 0f;
        }
        if (dir.sqrMagnitude < 0.0001f) return;

        var look = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, Time.deltaTime * 5f);
    }

    public void StartDive(Vector3 playerPos, float chargeUp)
    {
        _charging = true;
        _chargeTimer = 0f;
        _chargeUpTime = chargeUp;
        _diveTarget = playerPos;
    }

    void Update()
    {
        if (_leader == null) return;

        if (_charging)
        {
            _chargeTimer += Time.deltaTime;
            if (_chargeTimer >= _chargeUpTime)
            {
                _charging = false;
                _diving = true;
            }
            return;
        }

        if (_diving) DoDive();
    }

    private void DoDive()
    {
        Vector3 start = transform.position;

        float groundY = _diveTarget.y;
        if (Physics.Raycast(_diveTarget + Vector3.up * 20f, Vector3.down, out var gHit, 60f, _leader.data.groundMask))
            groundY = gHit.point.y;

        Vector3 toTarget = (_diveTarget - start);
        Vector3 dir = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.forward;

        Vector3 step = dir * _leader.data.diveSpeed * Time.deltaTime;
        if (Vector3.Distance(start, _diveTarget) > 3f)
            step += Vector3.up * (_leader.data.diveArcHeight * 0.5f) * Time.deltaTime;
        else
            step += Vector3.down * 0.5f * Time.deltaTime;

        Vector3 next = start + step;

        Vector3 seg = next - start;
        float segLen = Mathf.Max(seg.magnitude, 0.0001f);
        Vector3 segDir = seg / segLen;

        // Player hit -> damage + die
        if (Physics.SphereCast(start, _leader.data.diveHitRadius, segDir, out var hit, segLen, _leader.data.robotMask))
        {
            DealDamageViaTeamSystem(hit.collider, _leader.data.diveDamage);
            Instantiate(_leader.data.soldierExplosion, transform.position, Quaternion.identity);
            Destroy(gameObject);
            return;
        }

        // Ground hit along path -> die
        if (Physics.SphereCast(start, _leader.data.diveHitRadius, segDir, out var gAlong, segLen, _leader.data.groundMask))
        {
            Instantiate(_leader.data.soldierExplosion, transform.position, Quaternion.identity);
            Destroy(gameObject);
            return;
        }

        transform.position = next;

        // Fallback: reached ground level -> die
        if (next.y <= groundY + 0.05f)
        {
            Instantiate(_leader.data.soldierExplosion, transform.position, Quaternion.identity);
            Destroy(gameObject);
            return;
        }

        Vector3 f = (next - start); f.y = 0f;
        if (f.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
    }

    private void DealDamageViaTeamSystem(Collider c, int amount)
    {
        if (!c) return;

        var list = DamageObject.GetPlayerHealths(c.gameObject);
        if (list.Count == 0)
        {
            var parentHealth = c.GetComponentInParent<PlayerHealth>();
            if (parentHealth != null) list.Add(parentHealth);
        }
        if (list.Count > 0) DamageObject.Damage(amount, list[0]);
    }
}
