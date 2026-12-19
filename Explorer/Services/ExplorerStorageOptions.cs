using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;

namespace Explorer.Services
{
    public sealed class ExplorerStorageOptions
    {
        public static string DefaultDataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HandyScreenshot", "Explorer");
        public static string DefaultImageDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "HandyScreenshot", "Explorer");
        public string DataDirectory { get; set; } = DefaultDataDirectory;
        public string DefaultSaveRoot { get; set; } = DefaultImageDirectory;
        public bool IsCustomSavePath { get; set; }
        public string CustomSavePath { get; set; } = "";
        public bool IsSingleLayerSave { get; set; }
        public string SelectedFolder { get; set; } = "";
        public string FolderOrder { get; set; } = "";
        public string ActiveDirectory { get; set; } = "";

        public ExplorerStorageOptions Clone() => new()
        {
            DataDirectory=DataDirectory, DefaultSaveRoot=DefaultSaveRoot,
            IsCustomSavePath=IsCustomSavePath, CustomSavePath=CustomSavePath,
            IsSingleLayerSave=IsSingleLayerSave, SelectedFolder=SelectedFolder,
            FolderOrder=FolderOrder, ActiveDirectory=ActiveDirectory
        };

        public static ExplorerStorageOptions Load(string? dataDirectory=null, string? defaultSaveRoot=null)
        {
            var directory=dataDirectory??DefaultDataDirectory;
            var file=Path.Combine(directory,"explorer.json");
            if(File.Exists(file))
            {
                var stored=JsonSerializer.Deserialize<ExplorerStorageOptions>(File.ReadAllText(file))
                    ?? throw new InvalidDataException("Explorer 設定內容無效");
                stored.DataDirectory=directory;
                if(defaultSaveRoot!=null) stored.DefaultSaveRoot=defaultSaveRoot;
                return stored;
            }
            var result=new ExplorerStorageOptions { DataDirectory=directory, DefaultSaveRoot=defaultSaveRoot??DefaultImageDirectory };
            var legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HandyScreenshot","CaptureExplorer","Setting.xml");
            if(dataDirectory!=null) legacy=Path.Combine(dataDirectory,"Setting.xml");
            if(!File.Exists(legacy))return result;
            var document=XDocument.Load(legacy);
            var values=document.Root?.Elements("item").Where(x=>x.Attribute("name")!=null)
                .GroupBy(x=>(string)x.Attribute("name")!).ToDictionary(g=>g.Key,g=>g.Last().Value)
                ?? new Dictionary<string,string>();
            string Read(string name)=>values.TryGetValue(name,out var value)?value:"";
            result.IsCustomSavePath=bool.TryParse(Read("IsCustomSavePath"),out var custom)&&custom;
            result.CustomSavePath=Read("CustomSavePath");
            result.IsSingleLayerSave=bool.TryParse(Read("IsSingleLayerSave"),out var flat)&&flat;
            result.SelectedFolder=Read("SelectedFolder");
            result.FolderOrder=Read("FolderOrder");
            if(defaultSaveRoot==null)
                result.DefaultSaveRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"HandyScreenshot","CaptureExplorer");
            return result;
        }

        public string GetRootPath()
        {
            var value=IsCustomSavePath?CustomSavePath:DefaultSaveRoot;
            if(string.IsNullOrWhiteSpace(value)||!Path.IsPathFullyQualified(value))
                throw new ArgumentException("請設定完整的圖片資料夾路徑。");
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
        }

        public static bool IsWithin(string path,string root)
        {
            path=Path.GetFullPath(path);
            root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            return path.Equals(root,StringComparison.OrdinalIgnoreCase)||
                path.StartsWith(Path.EndsInDirectorySeparator(root)?root:root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        }

        public static void ValidateName(string name)
        {
            if(string.IsNullOrWhiteSpace(name)||name is "." or ".."||
               name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.EndsWith(".")||name.EndsWith(" "))
                throw new ArgumentException("請輸入有效的名稱。");
        }

        public string[] GetFolders()
        {
            var root=GetRootPath();
            if(!Directory.Exists(root))return Array.Empty<string>();
            var names=Directory.GetDirectories(root).Select(p=>Path.GetFileName(p)).ToArray();
            return FolderOrder.Split('\t').Where(n=>names.Contains(n,StringComparer.OrdinalIgnoreCase))
                .Concat(names.OrderBy(n=>n,StringComparer.CurrentCultureIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public string GetSaveFolder(bool create=false)
        {
            var root=GetRootPath();
            if(IsSingleLayerSave) { if(create)Directory.CreateDirectory(root);return root; }
            if(!string.IsNullOrEmpty(ActiveDirectory)&&IsWithin(ActiveDirectory,root)&&Directory.Exists(ActiveDirectory))
                return ActiveDirectory;
            var names=GetFolders();
            SelectedFolder=names.FirstOrDefault(n=>n.Equals(SelectedFolder,StringComparison.OrdinalIgnoreCase))
                ?? names.FirstOrDefault() ?? "新增資料夾";
            var folder=Path.Combine(root,SelectedFolder);
            if(create)Directory.CreateDirectory(folder);
            return folder;
        }

        public string GetSaveFilePath(string extension)
        {
            if(extension!="png"&&extension!="jpg")throw new ArgumentException("圖片格式必須是 PNG 或 JPG");
            var folder=GetSaveFolder(true);
            var stem=DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
            var path=Path.Combine(folder,stem+"."+extension);
            for(int index=1;File.Exists(path)||Directory.Exists(path);index++)
                path=Path.Combine(folder,stem+" ("+index+")."+extension);
            return path;
        }

        public void Save()
        {
            Directory.CreateDirectory(DataDirectory);
            var file=Path.Combine(DataDirectory,"explorer.json");
            var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
                if(File.Exists(file))File.Replace(temp,file,file+".bak");
                else File.Move(temp,file);
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
        }
    }
}

