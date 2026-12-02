using UnityEngine;

namespace Lair.Character
{
    //# 몬스터용 — Heroes 레지스트리에서 영웅 검색.
    [RequireComponent(typeof(LairCharacter))]
    public class MonsterTargetProvider : MonoBehaviour, ITargetProvider
    {
        private IHealth _selfHealth;
        private IAttacker _selfAttacker;
        private MonsterTag _tag;

        private void Awake()
        {
            LairCharacter character = GetComponent<LairCharacter>();
            _selfHealth = character.Get<IHealth>();
            _selfAttacker = character.Get<IAttacker>();
            _tag = GetComponent<MonsterTag>();
        }

        private void OnEnable()
        {
            if (_selfHealth != null)
                CharacterRegistry.RegisterMonster(transform, _selfHealth, _selfAttacker, _tag);
        }

        private void OnDisable()
        {
            CharacterRegistry.UnregisterMonster(transform);
        }

        public bool TryFindNearest(Vector3 from, out Transform target, out IHealth health)
            => CharacterRegistry.TryFindNearestHero(from, out target, out health);

        public bool TryGetThreatCentroid(Vector3 from, float radius, out Vector3 centroid, out int count)
            => CharacterRegistry.TryGetThreatCentroidHero(from, radius, out centroid, out count);

        //# 몬스터는 FleeMode 미사용(영웅 전용) — 인터페이스 구현 충족용. 도주 분기에 도달하지 않음.
        public bool TryGetFleeCentroid(Vector3 from, float radius, out Vector3 centroid, out int count)
            => CharacterRegistry.TryGetThreatCentroidHero(from, radius, out centroid, out count);
    }
}
