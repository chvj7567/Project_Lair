using System.Collections.Generic;
using Lair.Data;

namespace Lair.Meta
{
    //# 유물 장착·제작 규칙 순수 함수 (relic-rework §2.1·§2.2) — 프로필만 바꾸고 저장은 호출부가 한다. Unity 비의존.
    //# "찬 칸" 은 DB 에 있는 유물이 든 칸만 센다(E-2). 칸 번호가 equipSlotCount 이상인 행은 읽는 쪽이 무시한다(E-3).
    public static class RelicEquipment
    {
        //# Equip 의 slot 인자 — 가장 낮은 번호의 빈 칸에 장착.
        public const int AutoSlot = -1;

        public static int SlotCount(RelicDatabase db)
        {
            return db != null && db.Config != null ? db.Config.equipSlotCount : 0;
        }

        //# 칸에 장착된 유효 유물 id — 범위 밖 칸·빈 칸·DB 에 없는 유물이면 null.
        public static string EquippedAt(MetaProfile profile, RelicDatabase db, int slot)
        {
            if (profile == null || db == null || slot < 0 || slot >= SlotCount(db))
                return null;
            string relicId = profile.GetEquippedRelicAt(slot);
            return relicId != null && db.Get(relicId) != null && profile.HasRelic(relicId) ? relicId : null;
        }

        public static bool IsEquipped(MetaProfile profile, RelicDatabase db, string relicId)
        {
            if (profile == null || db == null || db.Get(relicId) == null)
                return false;
            int slot = profile.GetEquippedSlotOf(relicId);
            return slot >= 0 && slot < SlotCount(db);
        }

        //# 유효하게 장착된 유물 id — 칸 번호 순. 전투 집계와 도감 카운트가 공유한다.
        public static List<string> EquippedIds(MetaProfile profile, RelicDatabase db)
        {
            List<string> ids = new List<string>();
            int count = SlotCount(db);
            for (int slot = 0; slot < count; ++slot)
            {
                string relicId = EquippedAt(profile, db, slot);
                if (relicId != null)
                {
                    ids.Add(relicId);
                }
            }
            return ids;
        }

        public static int EquippedCount(MetaProfile profile, RelicDatabase db) => EquippedIds(profile, db).Count;

        //# 가장 낮은 번호의 빈 칸 — 없으면 -1(질의 결과 표현).
        public static int FirstEmptySlot(MetaProfile profile, RelicDatabase db)
        {
            int count = SlotCount(db);
            for (int slot = 0; slot < count; ++slot)
            {
                if (EquippedAt(profile, db, slot) == null)
                    return slot;
            }
            return -1;
        }

        public static bool HasEmptySlot(MetaProfile profile, RelicDatabase db) => FirstEmptySlot(profile, db) >= 0;

        //# 장착 — slot 이 AutoSlot 이면 빈 칸 중 최저 번호, 지정하면 그 칸(차 있으면 그 칸의 유물과 교체). 같은 유물 2칸·미보유는 거부.
        public static ERelicEquipResult Equip(MetaProfile profile, RelicDatabase db, string relicId, int slot = AutoSlot)
        {
            if (profile == null || db == null || db.Get(relicId) == null)
                return ERelicEquipResult.UnknownRelic;
            if (profile.HasRelic(relicId) == false)
                return ERelicEquipResult.NotOwned;
            if (IsEquipped(profile, db, relicId))
                return ERelicEquipResult.AlreadyEquipped;
            int target = slot;
            if (slot == AutoSlot)
            {
                target = FirstEmptySlot(profile, db);
                if (target < 0)
                    return ERelicEquipResult.NoEmptySlot;
            }
            else if (slot < 0 || slot >= SlotCount(db))
            {
                return ERelicEquipResult.InvalidSlot;
            }
            profile.SetEquippedRelic(target, relicId);
            return ERelicEquipResult.Ok;
        }

        //# 새로 얻은 유물 자동 장착 (relic-rework §2.2) — 빈 칸이 있을 때만. 반환 = 장착했는가.
        public static bool TryAutoEquip(MetaProfile profile, RelicDatabase db, string relicId)
        {
            return Equip(profile, db, relicId, AutoSlot) == ERelicEquipResult.Ok;
        }

        //# 장착 해제 — 조각을 주지 않는다. 반환 = 해제했는가(장착 중이 아니면 false).
        public static bool Unequip(MetaProfile profile, RelicDatabase db, string relicId)
        {
            if (profile == null || db == null)
                return false;
            int slot = profile.GetEquippedSlotOf(relicId);
            if (slot < 0)
                return false;
            profile.ClearEquippedSlot(slot);
            return true;
        }

        //# 제작 가능 판정(부수효과 0) — 제작 버튼의 활성·비활성을 VM 이 이 결과로 정한다.
        public static ERelicCraftResult CheckCraft(MetaProfile profile, RelicDatabase db, GrowthDatabase growth, string relicId)
        {
            if (profile == null || db == null || growth == null || growth.HasShards == false)
                return ERelicCraftResult.Unavailable;
            RelicData data = db.Get(relicId);
            if (data == null)
                return ERelicCraftResult.UnknownRelic;
            if (profile.HasRelic(relicId))
                return ERelicCraftResult.AlreadyOwned;
            int cost = growth.CraftCost(data.Rarity);
            if (cost < 1)
                return ERelicCraftResult.Unavailable;
            return profile.GetCurrency(ECurrency.RelicShard) >= cost ? ERelicCraftResult.Ok : ERelicCraftResult.Insufficient;
        }

        //# 제작 — 조각 차감 + 유물 추가 + 빈 칸 자동 장착을 한 번에(저장은 호출부가 1회). RelicMissStreak 은 건드리지 않는다.
        public static ERelicCraftResult Craft(MetaProfile profile, RelicDatabase db, GrowthDatabase growth, string relicId, out bool autoEquipped)
        {
            autoEquipped = false;
            ERelicCraftResult check = CheckCraft(profile, db, growth, relicId);
            if (check != ERelicCraftResult.Ok)
                return check;
            int cost = growth.CraftCost(db.Get(relicId).Rarity);
            profile.TrySpendCurrency(ECurrency.RelicShard, cost);
            profile.AddRelic(relicId);
            autoEquipped = TryAutoEquip(profile, db, relicId);
            return ERelicCraftResult.Ok;
        }
    }
}
