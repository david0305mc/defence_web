using System.IO;
using DefenceWeb.Persistence;
using UnityEngine;

namespace DefenceWeb.Game
{
    /// <summary>
    /// 키마다 파일 하나를 쓰는 저장소(Application.persistentDataPath/saves).
    /// 임시 파일에 먼저 쓰고 바꿔 넣어, 쓰는 도중 꺼져도 이전 파일이 남는다.
    /// </summary>
    public sealed class FileStorage : IKeyValueStorage
    {
        private readonly string _directory;

        public FileStorage(string directory = null)
        {
            _directory = directory ?? Path.Combine(Application.persistentDataPath, "saves");
            Directory.CreateDirectory(_directory);
        }

        public string Folder => _directory;

        private string PathOf(string key) => Path.Combine(_directory, key + ".json");

        public string GetItem(string key)
        {
            string path = PathOf(key);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        public void SetItem(string key, string value)
        {
            string path = PathOf(key);
            string temp = path + ".tmp";
            File.WriteAllText(temp, value);
            if (!File.Exists(path))
            {
                File.Move(temp, path);
                return;
            }
            try
            {
                File.Replace(temp, path, null);
            }
            catch (System.PlatformNotSupportedException)
            {
                File.Delete(path);
                File.Move(temp, path);
            }
        }

        public void RemoveItem(string key)
        {
            string path = PathOf(key);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
