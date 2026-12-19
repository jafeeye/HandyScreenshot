using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using LightningDB;

namespace HandyScreenshot.Helpers
{
    internal static class NoteImageImport
    {
        internal static void FromPreviousNotebook(Notebook book, string previousFolder, string newFolder)
        {
            var keys = book.Papers.SelectMany(p => Regex.Matches(p.Content ?? "", @"!\[[^\]]*\]\(i:([a-zA-Z0-9_-]+)\)").Cast<Match>())
                .Select(m => m.Groups[1].Value).Distinct().ToArray();
            if (keys.Length == 0) return;
            var images = Path.Combine(newFolder, "images");
            Directory.CreateDirectory(images);
            var snapshot = Path.Combine(newFolder, Guid.NewGuid().ToString("N") + ".snapshot");
            try
            {
                File.Copy(Path.Combine(previousFolder, "note-assets.lmdb"), snapshot);
                using var env = new LightningEnvironment(snapshot) { MaxDatabases = 4 };
                env.Open(EnvironmentOpenFlags.NoSubDir | EnvironmentOpenFlags.NoLock | EnvironmentOpenFlags.ReadOnly);
                using var transaction = env.BeginTransaction(TransactionBeginFlags.ReadOnly);
                using var database = transaction.OpenDatabase("blob");
                foreach (var key in keys)
                {
                    if (!transaction.TryGet(database, Encoding.ASCII.GetBytes(key), out byte[] bytes))
                        throw new InvalidDataException("原便籤缺少圖片：" + key);
                    var target = Path.Combine(images, key);
                    File.WriteAllBytes(target + ".new", bytes);
                    File.Move(target + ".new", target, true);
                }
            }
            finally { if (File.Exists(snapshot)) File.Delete(snapshot); }
        }
    }
}
