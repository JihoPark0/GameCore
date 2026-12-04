using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 표 CSV에 맞춰 생성 코드, 표 에셋, <see cref="TableList"/>를 맞춘다. CSV를 저장하거나 플레이를 멈추면 저절로 불린다.
    /// <list type="number">
    /// <item>CSV마다 코드를 만든다. 머리줄에 문제가 있으면 그 표는 이전 코드를 그대로 두고 알린다. 내용이 같으면 파일을 쓰지 않는다(컴파일 없음).</item>
    /// <item>CSV가 없어진 표는 생성 코드와 표 에셋을 지운다. (생성 폴더 안의 것만)</item>
    /// <item>코드가 바뀌었으면 컴파일이 끝난 뒤에, 아니면 바로 표 에셋을 만들거나 CSV로 채우고 TableList를 맞춘다.</item>
    /// </list>
    /// </summary>
    [InitializeOnLoad]
    public static class TableUpdater
    {
        const string TablesFile = "Tables.cs";

        static TableUpdater()
        {
            // 컴파일이 끝날 때마다 표 에셋을 CSV에 맞춘다. 표 코드를 새로 만든 뒤뿐 아니라,
            // enum처럼 CSV 밖의 코드가 바뀌어 전에는 읽지 못하던 값을 읽을 수 있게 된 때도 반영되도록.
            // 비용: 컴파일마다 한 번, CSV를 모두 해석한다. (표 수십 개, 수백 KB에서 수십 ms 정도)
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return; // 플레이 시작 때는 TableDatabase가 채운다
                SyncAssets(DataTableConfig.Load(), reportChanges: false, skip: null);
            };
        }

        [MenuItem("Tools/GameCore/표 다시 만들기", priority = 2)]
        static void Menu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[GameCore] 플레이 중에는 표 코드를 만들 수 없습니다. 멈추면 저절로 만듭니다.");
                return;
            }
            UpdateAll(reportChanges: false);
        }

        /// <summary>
        /// 모든 표를 CSV에 맞춘다. 플레이 중에는 부르지 않는다. (컴파일되면 플레이가 망가지므로)
        /// </summary>
        /// <param name="reportChanges">표 에셋에서 CSV와 다르던 값을 로그로 알릴지. (플레이를 멈출 때)</param>
        public static void UpdateAll(bool reportChanges)
        {
            var config = DataTableConfig.Load();
            if (!CheckFolders(config)) return;

            var errors = new TableErrors();
            var csvs = ListCsv(config, errors);
            var enums = new EnumLookup();
            var types = TableTypes();

            bool codeChanged = false;
            var schemaChanged = new HashSet<string>();
            var withCode = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var (name, path) in csvs)
            {
                string file = CodePath(config, name);
                string old = ReadGenerated(file);
                string code = GenerateFor(name, path, config, enums, errors);
                if (code == null)
                {
                    // 오류: 이전 코드를 그대로 둔다. (안전장치 ①②)
                    if (old != null) withCode.Add(name);
                    continue;
                }
                withCode.Add(name);
                if (code == old) continue;

                if (old == null && File.Exists(file))
                {
                    errors.Add(name, $"{file}이 생성 파일이 아니라 덮어쓰지 않았습니다. (같은 이름의 클래스가 있으면 지우거나 이름을 바꿔 주세요)");
                    withCode.Remove(name);
                    continue;
                }
                WriteFile(file, code);
                codeChanged = true;
                schemaChanged.Add(name);
            }

            // CSV가 없어진 표: 표 에셋과 생성 코드를 지운다.
            foreach (var file in Directory.Exists(config.codeFolder) ? Directory.GetFiles(config.codeFolder, "*Table.cs") : Array.Empty<string>())
            {
                string name = Path.GetFileNameWithoutExtension(file);
                name = name.Substring(0, name.Length - "Table".Length);
                if (csvs.Exists(c => c.name == name) || ReadGenerated(file) == null) continue;

                if (types.TryGetValue(QualifiedName(config, name + "Table"), out var type))
                    foreach (var asset in FindAssets(type))
                    {
                        string assetPath = AssetDatabase.GetAssetPath(asset);
                        if (IsInside(assetPath, config.assetFolder)) AssetDatabase.DeleteAsset(assetPath);
                        else Debug.LogWarning($"[GameCore] 표 '{name}'의 CSV가 없어졌지만 표 에셋이 생성 폴더 밖에 있어 지우지 않았습니다: {assetPath}", asset);
                    }
                AssetDatabase.DeleteAsset(ToAssetPath(file));
                Debug.Log($"[GameCore] 표 '{name}'의 CSV가 없어져 코드와 표 에셋을 지웠습니다.");
                codeChanged = true;
            }

            // Tables 접근 클래스
            string tablesFile = Path.Combine(config.codeFolder, TablesFile).Replace('\\', '/');
            string oldTables = ReadGenerated(tablesFile);
            if (withCode.Count == 0)
            {
                if (oldTables != null)
                {
                    AssetDatabase.DeleteAsset(tablesFile);
                    codeChanged = true;
                }
            }
            else
            {
                string tables = TableCodeGenerator.BuildTables(withCode, config.codeNamespace);
                if (tables != oldTables)
                {
                    if (oldTables == null && File.Exists(tablesFile))
                        errors.Add("Tables", $"{tablesFile}이 생성 파일이 아니라 덮어쓰지 않았습니다.");
                    else
                    {
                        WriteFile(tablesFile, tables);
                        codeChanged = true;
                    }
                }
            }

            if (errors.Count > 0)
                Debug.LogError("[GameCore] 표 코드를 만들지 못한 표가 있습니다. 그 표는 이전 코드를 그대로 둡니다.\n" + errors);

            // 열 구조가 그대로인 표는 지금 맞추고, 나머지는 컴파일 뒤에 맞춘다.
            SyncAssets(config, reportChanges, schemaChanged);
            if (codeChanged) AssetDatabase.Refresh(); // 컴파일이 끝나면 위 static 생성자가 나머지를 맞춘다
        }

        /// <summary>
        /// 표 CSV 하나로 코드를 만든다. 오류면 null. (CSV를 읽지 못하거나 머리줄에 문제가 있을 때)
        /// </summary>
        internal static string GenerateFor(string name, string path, DataTableConfig config, EnumLookup enums, TableErrors errors)
        {
            string nameError = TableCodeGenerator.CheckTableName(name);
            if (nameError != null)
            {
                errors.Add(name, nameError);
                return null;
            }
            if (!TableCsvFile.TryReadPath(path, out string text, out string readError))
            {
                errors.Add(name, readError);
                return null;
            }
            int before = errors.Count;
            var sheet = TableSheet.Parse(name, text, errors);
            if (errors.Count != before) return null;
            return TableCodeGenerator.Generate(name, path, sheet, config.codeNamespace, enums, errors);
        }

        /// <summary>
        /// 코드가 있는 표마다 표 에셋을 만들거나 찾아 CSV로 채우고, 표 양식 에셋과 TableList를 맞춘다.
        /// 저장하지 않은 값이 있던 표는 버려진 값을 로그로 알린다.
        /// </summary>
        /// <param name="skip">채우지 않을 표. (열 구조가 바뀌어 컴파일을 기다리는 표)</param>
        /// <param name="errorsOut">주면 오류를 여기에 모으고 로그를 남기지 않는다. (빌드 직전 검사)</param>
        /// <returns>표 에셋 목록 (TableList에 넣은 것)</returns>
        internal static List<TableAsset> SyncAssets(DataTableConfig config, bool reportChanges, ICollection<string> skip, TableErrors errorsOut = null)
        {
            var errors = errorsOut ?? new TableErrors();
            var types = TableTypes();
            var tables = new List<TableAsset>();

            foreach (var (name, path) in ListCsv(config, null))
            {
                if (!types.TryGetValue(QualifiedName(config, name + "Table"), out var type)) continue; // 코드가 아직 없음

                TableAsset asset = null;
                foreach (var found in FindAssets(type))
                {
                    asset = found;
                    break;
                }
                if (asset == null)
                {
                    TableFolders.Ensure(config.assetFolder);
                    asset = (TableAsset)ScriptableObject.CreateInstance(type);
                    string assetPath = $"{config.assetFolder}/{name}.asset";
                    AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(assetPath));
                }

                string guid = AssetDatabase.AssetPathToGUID(path);
                if (asset.CsvGuid != guid)
                {
                    asset.CsvGuid = guid;
                    EditorUtility.SetDirty(asset);
                }
                if (skip == null || !skip.Contains(name))
                {
                    bool report = reportChanges || TableSaver.HasUnsavedChanges(asset);
                    if (asset.FillFromCsv(errors, report))
                    {
                        var info = TableCsvInfo.Get(path);
                        if (info != null && info.Error == null) TableFormat.SyncFor(config, name, info.Columns);
                    }
                }
                AssetDatabase.SaveAssetIfDirty(asset);
                tables.Add(asset);
            }

            UpdateTableList(config, tables);
            if (errorsOut == null && errors.Count > 0) Debug.LogError("[GameCore] " + errors);
            return tables;
        }

        static void UpdateTableList(DataTableConfig config, List<TableAsset> tables)
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(TableList));
            TableList list = null;
            if (guids.Length > 1)
            {
                Debug.LogError($"[GameCore] TableList가 {guids.Length}개 있습니다. 하나만 남겨 주세요.");
                return;
            }
            if (guids.Length == 1) list = AssetDatabase.LoadAssetAtPath<TableList>(AssetDatabase.GUIDToAssetPath(guids[0]));
            if (list == null)
            {
                if (tables.Count == 0) return;
                string folder = config.tableListFolder.TrimEnd('/');
                if (Path.GetFileName(folder) != "Resources")
                {
                    Debug.LogError($"[GameCore] DataTableConfig의 TableList 폴더는 이름이 Resources여야 합니다: {folder}");
                    return;
                }
                TableFolders.Ensure(folder);
                list = ScriptableObject.CreateInstance<TableList>();
                AssetDatabase.CreateAsset(list, $"{folder}/{TableList.ResourcePath}.asset");
            }
            if (list.SetTables(tables))
            {
                EditorUtility.SetDirty(list);
                AssetDatabase.SaveAssetIfDirty(list);
            }
        }

        // ───────────────────────────── 도움 ─────────────────────────────

        static bool CheckFolders(DataTableConfig config)
        {
            if (!AssetDatabase.IsValidFolder(config.csvFolder))
            {
                // 폴더 이름을 잘못 적었을 때 모든 표 코드를 지우지 않도록 멈춘다.
                if (Directory.Exists(config.codeFolder) && Directory.GetFiles(config.codeFolder, "*Table.cs").Length > 0)
                    Debug.LogError($"[GameCore] 표 CSV 폴더가 없습니다: {config.csvFolder} (DataTableConfig 확인)");
                return false;
            }
            foreach (var folder in new[] { config.codeFolder, config.assetFolder, config.tableListFolder, config.formatFolder, config.idRecordFolder })
                if (!folder.StartsWith("Assets/"))
                {
                    Debug.LogError($"[GameCore] DataTableConfig의 폴더는 Assets/로 시작해야 합니다: {folder}");
                    return false;
                }
            return true;
        }

        /// <summary>CSV 폴더의 모든 표 CSV. (이름, 경로) 이름이 겹치면 뒤의 것은 오류.</summary>
        internal static List<(string name, string path)> ListCsv(DataTableConfig config, TableErrors errors)
        {
            var result = new List<(string, string)>();
            if (!Directory.Exists(config.csvFolder)) return result;
            var seen = new Dictionary<string, string>();
            var files = Directory.GetFiles(config.csvFolder, "*.csv", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var f in files)
            {
                string path = f.Replace('\\', '/');
                string name = Path.GetFileNameWithoutExtension(path);
                if (seen.TryGetValue(name, out var first))
                {
                    errors?.Add(name, $"이름이 같은 CSV가 두 개입니다: {first}, {path}");
                    continue;
                }
                seen.Add(name, path);
                result.Add((name, path));
            }
            return result;
        }

        static List<(string name, string path)> _csvList;
        static string _csvListFolder;

        /// <summary>
        /// <see cref="ListCsv"/>를 기억해 둔 것. 인스펙터처럼 자주 부르는 곳에서 쓴다. CSV가 더해지거나 지워지면 다시 찾는다.
        /// </summary>
        internal static List<(string name, string path)> ListCsvCached(DataTableConfig config)
        {
            if (_csvList == null || _csvListFolder != config.csvFolder)
            {
                _csvList = ListCsv(config, null);
                _csvListFolder = config.csvFolder;
            }
            return _csvList;
        }

        /// <summary>CSV가 더해지거나 지워지거나 옮겨졌을 때 부른다.</summary>
        internal static void ForgetCsvList() => _csvList = null;

        internal static bool IsCsvInFolder(DataTableConfig config, string path) =>
            path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) && IsInside(path, config.csvFolder);

        internal static string CodePath(DataTableConfig config, string name) => $"{config.codeFolder}/{name}Table.cs";

        /// <summary>생성 파일이면 내용, 없거나 사람이 만든 파일이면 null.</summary>
        internal static string ReadGenerated(string file)
        {
            if (!File.Exists(file)) return null;
            string text = File.ReadAllText(file);
            return text.StartsWith(TableCodeGenerator.Marker, StringComparison.Ordinal) ? text : null;
        }

        static void WriteFile(string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text, new System.Text.UTF8Encoding(false));
        }

        static Dictionary<string, Type> TableTypes()
        {
            var map = new Dictionary<string, Type>();
            foreach (var t in TypeCache.GetTypesDerivedFrom<TableAsset>())
                if (!t.IsAbstract && t.FullName != null) map[t.FullName] = t;
            return map;
        }

        static string QualifiedName(DataTableConfig config, string typeName) =>
            string.IsNullOrEmpty(config.codeNamespace) ? typeName : config.codeNamespace + "." + typeName;

        static IEnumerable<TableAsset> FindAssets(Type type)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + type.Name))
            {
                var asset = AssetDatabase.LoadAssetAtPath<TableAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && asset.GetType() == type) yield return asset;
            }
        }

        static bool IsInside(string path, string folder) =>
            path.StartsWith(folder.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase);

        static string ToAssetPath(string file) => file.Replace('\\', '/');
    }

    /// <summary>폴더 만들기.</summary>
    internal static class TableFolders
    {
        /// <summary>Assets/로 시작하는 폴더를 중간 폴더까지 만든다.</summary>
        public static void Ensure(string folder)
        {
            folder = folder.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
