using System.Collections.Generic;
using DefenceWeb.Simulation;

namespace DefenceWeb.Persistence
{
    /// <summary>
    /// SaveData ↔ 웹과 같은 JSON. 키 순서도 웹 serialize()와 같게 쓴다.
    /// 읽을 때 타입이 맞지 않으면 웹 restore()가 거부하던 것과 같은 오류(SaveFormatException)를 낸다.
    /// </summary>
    public static class SaveCodec
    {
        public static string ToJson(SaveData s)
        {
            var w = new Json.Writer();
            w.BeginObject();
            w.Key("saveVersion").Value(s.saveVersion);
            if (s.hero != null)
            {
                w.Key("hero").BeginObject();
                w.Key("selected").Value(s.hero.selected);
                if (s.hero.stacks.HasValue) w.Key("stacks").Value(s.hero.stacks.Value);
                if (s.hero.autoSkills.HasValue) w.Key("autoSkills").Value(s.hero.autoSkills.Value);
                w.EndObject();
            }
            if (s.campaignComplete.HasValue) w.Key("campaignComplete").Value(s.campaignComplete.Value);
            w.Key("lastSavedAt").Value(s.lastSavedAt);
            if (s.resources != null)
            {
                w.Key("resources").BeginObject();
                if (s.resources.gold.HasValue) w.Key("gold").Value(s.resources.gold.Value);
                if (s.resources.wood.HasValue) w.Key("wood").Value(s.resources.wood.Value);
                if (s.resources.stone.HasValue) w.Key("stone").Value(s.resources.stone.Value);
                w.EndObject();
            }
            w.Key("buildings").BeginArray();
            if (s.buildings != null)
            {
                foreach (var b in s.buildings)
                {
                    w.BeginObject();
                    w.Key("id").Value(b.id);
                    w.Key("type").Value(b.type);
                    w.Key("x").Value(b.x);
                    w.Key("z").Value(b.z);
                    w.Key("rotation").Value(b.rotation);
                    w.Key("level").Value(b.level);
                    w.Key("hp").Value(b.hp);
                    w.Key("maxHp").Value(b.maxHp);
                    if (b.rank.HasValue) w.Key("rank").Value(b.rank.Value);
                    w.Key("specialization").Value(b.specialization);
                    if (b.targetPriority != null) w.Key("targetPriority").Value(b.targetPriority);
                    w.EndObject();
                }
            }
            w.EndArray();
            w.Key("wave").Value(s.wave);
            w.Key("territory").Value(s.territory);
            if (s.rally != null) w.Key("rally").BeginObject().Key("x").Value(s.rally.x).Key("z").Value(s.rally.z).EndObject();
            if (s.auto.HasValue) w.Key("auto").Value(s.auto.Value);
            if (s.battleInterrupted.HasValue) w.Key("battleInterrupted").Value(s.battleInterrupted.Value);
            if (s.pendingResult == null) w.Key("pendingResult").Null();
            else
            {
                var r = s.pendingResult;
                w.Key("pendingResult").BeginObject()
                    .Key("win").Value(r.win).Key("reward").Value(r.reward).Key("kills").Value(r.kills)
                    .Key("wave").Value(r.wave).Key("complete").Value(r.complete)
                    .EndObject();
            }
            if (s.resetRevision != null) w.Key("resetRevision").Value(s.resetRevision);
            w.EndObject();
            return w.ToString();
        }

        public static SaveData FromJson(string json)
        {
            object root;
            try { root = Json.Parse(json); }
            catch (Json.ParseException e) { throw new SaveFormatException("저장 형식 오류: " + e.Message); }
            return FromNode(root);
        }

        /// <summary>이미 파싱한 JSON 값에서 읽는다.</summary>
        public static SaveData FromNode(object root)
        {
            if (!(root is Dictionary<string, object> o)) throw new SaveFormatException("저장 형식 오류");
            var s = new SaveData
            {
                saveVersion = Int(o, "saveVersion", "저장 형식 오류"),
                lastSavedAt = Num(o, "lastSavedAt", "진행 오류"),
                wave = Int(o, "wave", "진행 오류"),
                territory = Int(o, "territory", "진행 오류"),
                campaignComplete = Get(o, "campaignComplete") as bool?,
                auto = Get(o, "auto") is bool auto ? auto : (bool?)null,
                battleInterrupted = Truthy(Get(o, "battleInterrupted")),
                resetRevision = Get(o, "resetRevision") as string,
            };
            if (Get(o, "hero") is Dictionary<string, object> h)
            {
                s.hero = new SaveHero
                {
                    selected = Get(h, "selected") as string,
                    stacks = OptInt(h, "stacks", "영웅 성장 저장 오류"),
                    autoSkills = Get(h, "autoSkills") is bool a ? a : (bool?)null,
                };
                if (Get(h, "autoSkills") != null && !(Get(h, "autoSkills") is bool)) throw new SaveFormatException("영웅 성장 저장 오류");
            }
            if (Get(o, "resources") is Dictionary<string, object> r)
            {
                s.resources = new SaveResources
                {
                    gold = Get(r, "gold") as double?,
                    wood = Get(r, "wood") as double?,
                    stone = Get(r, "stone") as double?,
                };
            }
            if (Get(o, "buildings") is List<object> list)
            {
                s.buildings = new List<SaveBuilding>(list.Count);
                foreach (var item in list)
                {
                    if (!(item is Dictionary<string, object> b)) throw new SaveFormatException("건물 오류");
                    s.buildings.Add(new SaveBuilding
                    {
                        id = Int(b, "id", "건물 오류"),
                        type = Get(b, "type") as string,
                        x = Int(b, "x", "건물 오류"),
                        z = Int(b, "z", "건물 오류"),
                        rotation = Int(b, "rotation", "건물 오류"),
                        level = Int(b, "level", "건물 오류"),
                        hp = Num(b, "hp", "건물 오류"),
                        maxHp = Num(b, "maxHp", "건물 오류"),
                        rank = OptInt(b, "rank", "합성 등급 오류"),
                        specialization = SpecializationValue(b),
                        targetPriority = OptString(b, "targetPriority", "표적 우선순위 오류"),
                    });
                }
            }
            if (Get(o, "rally") is Dictionary<string, object> rally && Get(rally, "x") is double rx && Get(rally, "z") is double rz)
                s.rally = new SaveRally { x = rx, z = rz };
            if (Get(o, "pendingResult") is Dictionary<string, object> p)
            {
                s.pendingResult = new SaveResult
                {
                    win = Truthy(Get(p, "win")) == true,
                    reward = Get(p, "reward") is double reward ? reward : 0,
                    kills = Get(p, "kills") is double kills ? (int)kills : 0,
                    wave = Get(p, "wave") is double pw && JsMath.IsInteger(pw) ? (int)pw : -1,
                    complete = Truthy(Get(p, "complete")) == true,
                };
            }
            return s;
        }

        private static object Get(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) ? v : null;

        private static double Num(Dictionary<string, object> o, string key, string error)
        {
            if (Get(o, key) is double v) return v;
            throw new SaveFormatException(error);
        }

        private static int Int(Dictionary<string, object> o, string key, string error)
        {
            if (Get(o, key) is double v && JsMath.IsInteger(v) && v >= int.MinValue && v <= int.MaxValue) return (int)v;
            throw new SaveFormatException(error);
        }

        private static int? OptInt(Dictionary<string, object> o, string key, string error)
        {
            if (!o.ContainsKey(key)) return null;
            return Int(o, key, error);
        }

        private static string OptString(Dictionary<string, object> o, string key, string error)
        {
            var v = Get(o, key);
            if (v == null) return null;
            if (v is string text) return text;
            throw new SaveFormatException(error);
        }

        private static string SpecializationValue(Dictionary<string, object> b)
        {
            var v = Get(b, "specialization");
            if (v == null) return null;
            if (v is string text) return text;
            throw new SaveFormatException("타워 특화 오류");
        }

        private static bool? Truthy(object v)
        {
            if (v == null) return null;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }
    }
}
