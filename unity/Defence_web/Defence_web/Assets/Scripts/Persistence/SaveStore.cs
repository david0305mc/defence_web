using System;
using DefenceWeb.Simulation;

namespace DefenceWeb.Persistence
{
    /// <summary>키-값 저장소. Unity에서는 파일 저장소, 테스트에서는 메모리 저장소를 쓴다.</summary>
    public interface IKeyValueStorage
    {
        string GetItem(string key);
        void SetItem(string key, string value);
        void RemoveItem(string key);
    }

    public struct LoadResult
    {
        public SaveData Saved;
        public string Warning;
    }

    public struct ResetResult
    {
        public bool CleanupPending;
    }

    /// <summary>
    /// 저장·백업·초기화 규칙. 웹 save-store.js 포팅.
    /// - 저장할 때 이전 저장을 백업 키로 옮긴다.
    /// - 불러올 때 저장이 손상되면 백업을 쓴다.
    /// - 초기화는 기록 한 번으로 확정하고, 낡은 백업이 진행을 되살리지 못하게 한다.
    /// </summary>
    public sealed class SaveStore
    {
        public const string SaveKey = "verdant-keep-save-v1";
        public const string BackupKey = SaveKey + "-backup";
        public const string MigrationBackupKey = SaveKey + "-before-tower-limits";
        public const string ResetKey = SaveKey + "-reset";

        private sealed class ResetRecord
        {
            public string Revision;
            public SaveData Saved;
        }

        private readonly bool _enabled;
        private readonly Func<IKeyValueStorage> _storage;
        private readonly Action<SaveData> _validate;
        private readonly Func<string> _revision;
        private bool _loaded;
        private string _sessionRevision;

        public SaveStore(Func<IKeyValueStorage> storage, Action<SaveData> validate = null, Func<string> revision = null, bool enabled = true)
        {
            _enabled = enabled;
            _storage = storage;
            _validate = validate ?? (_ => { });
            _revision = revision ?? (() => Guid.NewGuid().ToString());
        }

        private ResetRecord ReadResetRecord(IKeyValueStorage store)
        {
            string raw = store.GetItem(ResetKey);
            if (string.IsNullOrEmpty(raw)) return null;
            object parsed = Json.Parse(raw);
            if (!(parsed is System.Collections.Generic.Dictionary<string, object> o)
                || !(o.TryGetValue("revision", out var rev) && rev is string revision && revision.Length > 0)
                || !o.TryGetValue("saved", out var savedNode) || !(savedNode is System.Collections.Generic.Dictionary<string, object>))
                throw new SaveFormatException("초기화 기록을 읽지 못했습니다.");
            var saved = SaveCodec.FromNode(savedNode);
            if (saved.resetRevision != revision) throw new SaveFormatException("초기화 기록을 읽지 못했습니다.");
            _validate(saved);
            return new ResetRecord { Revision = revision, Saved = saved };
        }

        private ResetRecord Guard(IKeyValueStorage store)
        {
            var record = ReadResetRecord(store);
            if (!_loaded)
            {
                _sessionRevision = record?.Revision;
                _loaded = true;
            }
            if (record?.Revision != _sessionRevision) throw new InvalidOperationException("다른 곳에서 왕국을 초기화했습니다. 다시 시작해 주세요.");
            return record;
        }

        /// <summary>타워 한도 정리 전의 원래 저장을 한 번만 보관한다.</summary>
        public bool PreserveMigration(string originalJson)
        {
            if (!_enabled) return false;
            var store = _storage();
            if (Guard(store) != null) return true;
            if (string.IsNullOrEmpty(store.GetItem(MigrationBackupKey)) && originalJson != null) store.SetItem(MigrationBackupKey, originalJson);
            return true;
        }

        public string MigrationBackup()
        {
            if (!_enabled) return null;
            var store = _storage();
            return ReadResetRecord(store) != null ? null : store.GetItem(MigrationBackupKey);
        }

        public LoadResult Load()
        {
            if (!_enabled) return new LoadResult { Saved = null, Warning = "" };
            string warning = "";
            ResetRecord record;
            try
            {
                record = ReadResetRecord(_storage());
                _sessionRevision = record?.Revision;
                _loaded = true;
            }
            catch (Exception)
            {
                return new LoadResult { Saved = null, Warning = "초기화 기록을 읽지 못했습니다. 이전 진행은 자동으로 불러오지 않습니다." };
            }
            foreach (string key in new[] { SaveKey, BackupKey })
            {
                try
                {
                    string raw = _storage().GetItem(key);
                    if (string.IsNullOrEmpty(raw)) continue;
                    var saved = SaveCodec.FromJson(raw);
                    if (record != null && saved.resetRevision != record.Revision) continue;
                    _validate(saved);
                    return new LoadResult { Saved = saved, Warning = warning };
                }
                catch (Exception)
                {
                    warning = "저장 파일을 읽지 못해 이전 백업을 확인했습니다.";
                }
            }
            return new LoadResult { Saved = record?.Saved, Warning = warning };
        }

        public bool Save(Func<SaveData> serialize)
        {
            if (!_enabled) return false;
            var store = _storage();
            var record = Guard(store);
            var saved = serialize();
            if (record != null) saved.resetRevision = record.Revision;
            string raw = SaveCodec.ToJson(saved);
            string old = store.GetItem(SaveKey);
            if (!string.IsNullOrEmpty(old))
            {
                bool matches = record == null;
                if (record != null)
                {
                    try { matches = SaveCodec.FromJson(old).resetRevision == record.Revision; }
                    catch (Exception) { matches = false; }
                }
                if (matches) store.SetItem(BackupKey, old);
            }
            store.SetItem(SaveKey, raw);
            return true;
        }

        public ResetResult? Reset(Func<SaveData> serialize)
        {
            if (!_enabled) return null;
            var saved = serialize();
            _validate(saved);
            var store = _storage();
            string token = _revision();
            saved.resetRevision = token;
            string raw = SaveCodec.ToJson(saved);
            // 기록 한 번으로 초기화를 확정해 낡은 백업이 진행을 되살리지 못하게 한다.
            store.SetItem(ResetKey, "{\"revision\":" + Quote(token) + ",\"saved\":" + raw + "}");
            _sessionRevision = token;
            _loaded = true;
            try
            {
                store.SetItem(SaveKey, raw);
                store.SetItem(BackupKey, raw);
                store.RemoveItem(MigrationBackupKey);
                return new ResetResult { CleanupPending = false };
            }
            catch (Exception)
            {
                return new ResetResult { CleanupPending = true };
            }
        }

        private static string Quote(string text) => new Json.Writer().Value(text).ToString();
    }

    /// <summary>테스트·에디터용 메모리 저장소.</summary>
    public sealed class MemoryStorage : IKeyValueStorage
    {
        public readonly System.Collections.Generic.Dictionary<string, string> Items = new System.Collections.Generic.Dictionary<string, string>();

        public string GetItem(string key) => Items.TryGetValue(key, out var v) ? v : null;
        public void SetItem(string key, string value) => Items[key] = value;
        public void RemoveItem(string key) => Items.Remove(key);
    }
}
