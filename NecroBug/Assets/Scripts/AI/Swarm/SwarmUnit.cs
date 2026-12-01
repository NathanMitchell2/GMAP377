using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SwarmUnit : MonoBehaviour
{
    private class Personality
    {
        public float phase;
        public float angularSpeed;
        public float radiusMul;
        public float heightOffset;
        public float bobAmp, bobFreq;
        public float wanderAmp;
        public float noiseSeed;
        public float smoothTime;
        public float maxSpeed;
    }

    private EnemyAI _leader;
    private readonly List<SwarmSoldier> _soldiers = new();
    private readonly Dictionary<SwarmSoldier, Personality> _traits = new();

    public bool AllSoldiersDead => _soldiers.All(s => s == null);

    public void Bind(EnemyAI leader)
    {
        _leader = leader;
        _soldiers.Clear();
        _traits.Clear();

        var trs = leader.GetComponentsInChildren<Transform>(true);
        foreach (var tr in trs)
        {
            if (!tr || tr.gameObject == leader.gameObject) continue;
            if (!string.Equals(tr.name, "Bee Soldier", System.StringComparison.Ordinal)) continue;

            var s = tr.GetComponent<SwarmSoldier>();
            if (!s) s = tr.gameObject.AddComponent<SwarmSoldier>();
            s.Bind(leader);
            s.transform.SetParent(null, true);

            _soldiers.Add(s);
        }

        int count = Mathf.Max(1, _soldiers.Count);
        for (int i = 0; i < _soldiers.Count; i++)
        {
            float dir = Random.value < 0.75f ? 1f : -1f;
            _traits[_soldiers[i]] = new Personality
            {
                phase        = Mathf.PI * 2f * i / count + Random.Range(-0.4f, 0.4f),
                angularSpeed = dir * Random.Range(0.25f, 0.8f),
                radiusMul    = Random.Range(0.55f, 1.25f),
                heightOffset = Random.Range(-1.5f, 2.0f),
                bobAmp       = Random.Range(0.3f, 0.9f),
                bobFreq      = Random.Range(0.6f, 1.5f),
                wanderAmp    = Random.Range(0.12f, 0.28f),
                noiseSeed    = Random.Range(0f, 1000f),
                smoothTime   = Random.Range(0.35f, 0.9f),
                maxSpeed     = Random.Range(10f, 16f),
            };
        }
    }

    private void LateUpdate()
    {
        if (_leader != null) TickFormation();
    }

    public void TickFormation()
    {
        PurgeNulls();
        if (_soldiers.Count == 0 || _leader == null) return;

        float t       = Time.time;
        float radius  = _leader.data.swarmRadius;
        float tightness = Mathf.Max(0.1f, _leader.data.swarmReformLerp / 8f);
        Vector3 queen = _leader.transform.position;

        foreach (var s in _soldiers)
        {
            if (!s || !s.CanHoldFormation) continue;
            var p = _traits[s];

            float angle = p.phase + p.angularSpeed * t;
            Vector3 ring = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius * p.radiusMul);

            float n = p.noiseSeed;
            Vector3 wander = new Vector3(
                Mathf.PerlinNoise(n,          t * 0.35f) - 0.5f,
                (Mathf.PerlinNoise(n + 31.7f, t * 0.35f) - 0.5f) * 0.5f,
                Mathf.PerlinNoise(n + 67.3f, t * 0.35f) - 0.5f
            ) * (2f * radius * p.wanderAmp);
            float bob = Mathf.Sin(t * p.bobFreq * Mathf.PI * 2f + n) * p.bobAmp;

            Vector3 target = queen + ring + wander + Vector3.up * (p.heightOffset + bob);

            s.MoveTo(target, p.smoothTime / tightness, p.maxSpeed * tightness);
            s.FaceTravel(queen);
        }
    }

    public bool TryOrderOneDive()
    {
        PurgeNulls();
        var next = _soldiers.FirstOrDefault(s => s && s.CanDive);
        if (!next) return false;

        next.StartDive(_leader.player.position, _leader.data.diveWindup);
        return true;
    }

    private void PurgeNulls()
    {
        for (int i = _soldiers.Count - 1; i >= 0; i--)
        {
            if (_soldiers[i] != null) continue;
            _soldiers.RemoveAt(i);
        }
        if (_traits.Count != _soldiers.Count)
        {
            foreach (var dead in _traits.Keys.Where(k => k == null).ToList())
                _traits.Remove(dead);
        }
    }
}
