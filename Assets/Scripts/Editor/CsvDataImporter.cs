using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Fishwing.Data;
using Fishwing.Item;
using Fishwing.Weapon;
using UnityEditor;
using UnityEngine;

namespace Fishwing.EditorTools
{
    /// <summary>
    /// 메뉴 Fishwing > CSV에서 데이터 가져오기.
    /// Assets/02.Data/CSV 폴더의 CSV를 모두 읽어 플레이어(PlayerData)와 물고기 무기(FishWeaponData), 아이템(ItemData) 에셋을 만들거나 갱신하고, 스킬(MaceSkill) 에셋의 수치를 갱신한다.
    /// 스킬만 새로 만들지 않는 이유: 스킬마다 움직임 코드(SlamSkill, StabSkill 등)가 달라서, 표만 보고는 어떤 스킬인지 알 수 없다.
    /// 무슨 표인지는 파일 이름이 아니라 열 이름으로 구분한다. id가 같은 에셋은 새로 만들지 않고 값만 바꿔서, 씬이나 프리팹에 넣어 둔 연결이 끊기지 않는다.
    /// 게임 중에 CSV를 읽지 않고 에디터에서 미리 바꾸는 이유: 빌드에 CSV를 넣지 않아도 되고, 잘못 적은 칸을 플레이하기 전에 알 수 있다.
    /// </summary>
    public static class CsvDataImporter
    {
        private const string CsvFolder = "Assets/02.Data/CSV"; // 내려받은 CSV를 넣는 폴더
        private const string PlayerFolder = "Assets/02.Data/ScriptableData/Fisher"; // 플레이어 에셋을 만드는 폴더
        private const string WeaponFolder = "Assets/02.Data/ScriptableData/Fish_Enemy"; // 물고기 무기 에셋을 만드는 폴더. 적을 낚으면 그대로 무기가 되어서 적과 무기가 같은 데이터다
        private const string ItemFolder = "Assets/02.Data/ScriptableData/Item"; // 아이템 에셋을 만드는 폴더
        private const string DialogTitle = "CSV에서 데이터 가져오기"; // 결과 창 제목

        #region ImportAll - 메뉴에서 실행
        /// <summary>
        /// CSV 폴더의 파일을 하나씩 읽고 결과를 창과 Console에 보여 준다. 메뉴를 누르면 호출된다.
        /// 파일 하나가 잘못돼도 나머지는 계속 읽는다. 이유: 문제를 한 번에 다 보여 줘야 여러 번 다시 누르지 않는다.
        /// </summary>
        [MenuItem("Fishwing/CSV에서 데이터 가져오기")]
        private static void ImportAll()
        {
            Directory.CreateDirectory(CsvFolder);
            string[] files = Directory.GetFiles(CsvFolder, "*.csv");
            if (files.Length == 0)
            {
                AssetDatabase.Refresh(); // 방금 만든 폴더가 Project 창에 보이게
                EditorUtility.DisplayDialog(DialogTitle, $"{CsvFolder} 폴더에 CSV 파일을 넣고 다시 눌러 주세요.", "확인");
                return;
            }

            var problems = new List<string>(); // 모든 파일의 문제. 끝에 한꺼번에 보여 준다
            int count = 0; // 만들거나 갱신한 에셋 수
            foreach (string file in files)
            {
                string fileName = Path.GetFileName(file);
                try
                {
                    CsvTable table = CsvTable.Parse(ReadText(file));
                    if (!table.HasColumn("id")) table.Problems.Add("id 열이 없어 건너뜁니다. 첫 줄이 열 이름인지 확인해 주세요.");
                    else if (table.HasColumn("damage")) count += ImportRows<FishWeaponData>(table, WeaponFolder, d => d.Id, (d, row) => d.Apply(row));
                    else if (table.HasColumn("maxHP")) count += ImportRows<PlayerData>(table, PlayerFolder, d => d.Id, (d, row) => d.Apply(row));
                    else if (table.HasColumn("spCost")) count += ImportRows<MaceSkill>(table, null, d => d.Id, (d, row) => d.Apply(row));
                    else if (table.HasColumn("stat"))
                    {
                        count += ImportRows<ItemData>(table, ItemFolder, d => d.Id, (d, row) => d.Apply(row));
                        FillItemCatalog(table);
                    }
                    else table.Problems.Add("무슨 표인지 몰라 건너뜁니다. 무기 표에는 damage, 플레이어 표에는 maxHP, 스킬 표에는 spCost, 아이템 표에는 stat 열이 있어야 합니다.");
                    foreach (string problem in table.Problems) problems.Add($"{fileName} {problem}");
                }
                catch (DecoderFallbackException)
                {
                    problems.Add($"{fileName}: UTF-8이 아니라 한글이 깨집니다. 엑셀이면 'CSV UTF-8' 형식으로 저장해 주세요.");
                }
                catch (IOException e)
                {
                    problems.Add($"{fileName}: 파일을 읽지 못했습니다. {e.Message}");
                }
            }

            AssetDatabase.SaveAssets();
            foreach (string problem in problems) Debug.LogWarning($"[CSV] {problem}");
            string result = $"에셋 {count}개를 만들거나 갱신했습니다.";
            Debug.Log($"[CSV] {result}");
            if (problems.Count > 0) result += $"\n확인할 곳이 {problems.Count}군데 있습니다. Console 창을 봐 주세요.";
            EditorUtility.DisplayDialog(DialogTitle, result, "확인");
        }
        #endregion

        #region ReadText - 파일 읽기
        /// <summary>
        /// 파일을 UTF-8 글자로 읽는다. ImportAll이 호출한다.
        /// UTF-8이 아니면 일부러 예외를 낸다(throwOnInvalidBytes). 이유: 그냥 읽으면 한글이 깨진 채로 에셋에 저장된다.
        /// FileShare.ReadWrite로 여는 이유: 엑셀이 파일을 열어 두고 있어도 읽을 수 있다.
        /// </summary>
        private static string ReadText(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                return reader.ReadToEnd();
        }
        #endregion

        #region ImportRows - 줄마다 에셋 만들기
        /// <summary>
        /// 표의 줄마다 id가 같은 에셋을 찾아 값을 바꾸고, 없으면 folder에 새로 만든다. folder가 null이면(스킬) 만들지 않고 알려만 준다. 처리한 에셋 수를 돌려준다. ImportAll이 호출한다.
        /// 제네릭(T)으로 만든 이유: 플레이어와 무기가 하는 일이 똑같아서 한 번만 쓰면 된다. id를 읽는 법과 값을 넣는 법만 getId, apply로 받는다.
        /// 표에서 지운 줄의 에셋은 지우지 않고 알려만 준다. 이유: 어딘가에서 쓰고 있으면 연결이 끊긴다.
        /// </summary>
        private static int ImportRows<T>(CsvTable table, string folder, Func<T, int> getId, Action<T, CsvRow> apply) where T : ScriptableObject
        {
            if (folder != null) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh(); // 새 폴더를 Unity가 알아야 그 안에 에셋을 만들 수 있다
            var existing = new Dictionary<int, T>(); // 이미 있는 에셋. 폴더를 옮겨도 다시 만들지 않게 프로젝트 전체에서 id로 찾는다
            foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset == null) continue;
                int assetId = getId(asset); // 이 에셋의 번호
                if (assetId <= 0) table.Problems.Add($"{asset.name} 에셋에 id가 없어 표와 연결되지 않습니다. Inspector에서 id를 적어 주세요.");
                else if (existing.ContainsKey(assetId)) table.Problems.Add($"id {assetId}인 에셋이 두 개입니다({existing[assetId].name}, {asset.name}). {existing[assetId].name}에만 넣습니다. 복사해서 만들었으면 id를 바꿔 주세요.");
                else existing[assetId] = asset;
            }

            int count = 0; // 만들거나 갱신한 에셋 수
            var done = new HashSet<int>(); // 이번에 처리한 id. 같은 id가 두 번 나오면 뒤의 줄이 앞의 줄을 덮어쓰므로 막는다
            foreach (CsvRow row in table.Rows)
            {
                int id = row.GetInt("id", 0);
                if (id <= 0) continue; // 빈칸이나 글자는 GetInt가 이미 문제로 적었다
                if (!done.Add(id))
                {
                    table.Problems.Add($"id {id}가 두 번 나옵니다. 먼저 나온 줄만 씁니다.");
                    continue;
                }

                bool isNew = !existing.TryGetValue(id, out T data);
                if (isNew && folder == null)
                {
                    table.Problems.Add($"id {id}({row.GetText("name")})인 에셋이 없습니다. Create > Fishwing > 스킬에서 에셋을 만들고 id를 적은 뒤 다시 가져와 주세요.");
                    continue;
                }
                if (isNew) data = ScriptableObject.CreateInstance<T>();
                apply(data, row);
                if (isNew) AssetDatabase.CreateAsset(data, $"{folder}/{id}_{SafeName(row.GetText("name"))}.asset");
                else EditorUtility.SetDirty(data); // 값이 바뀐 것을 알려야 SaveAssets가 파일에 저장한다
                count++;
            }

            foreach (int id in existing.Keys)
                if (!done.Contains(id)) table.Problems.Add($"id {id}는 에셋이 있지만 표에 없습니다. 필요 없으면 직접 지워 주세요.");
            return count;
        }
        #endregion

        #region FillItemCatalog - 상점 목록 채우기
        /// <summary>
        /// 표에 있는 아이템을 표의 순서대로 아이템 목록(ItemCatalog)에 넣는다. ImportAll이 아이템 표를 읽은 뒤 호출한다.
        /// 표에서 지운 아이템은 에셋이 남아 있어도 목록에서 빠진다. 이유: 상점에 무엇이 나올지 표만 보고 알 수 있어야 한다.
        /// </summary>
        private static void FillItemCatalog(CsvTable table)
        {
            var byId = new Dictionary<int, ItemData>(); // id로 찾는 아이템 에셋
            foreach (string guid in AssetDatabase.FindAssets($"t:{nameof(ItemData)}"))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item != null && !byId.ContainsKey(item.Id)) byId.Add(item.Id, item);
            }
            var items = new List<ItemData>(); // 표의 순서대로 담은 목록
            foreach (CsvRow row in table.Rows)
                if (int.TryParse(row.GetText("id"), out int id) && byId.TryGetValue(id, out ItemData item) && !items.Contains(item)) items.Add(item);

            string[] catalogs = AssetDatabase.FindAssets($"t:{nameof(ItemCatalog)}"); // 보통 하나다
            if (catalogs.Length == 0) table.Problems.Add("아이템 목록(ItemCatalog) 에셋이 없어 상점에 나오지 않습니다. Create > Fishwing > 데이터 > 아이템 목록으로 만들어 주세요.");
            foreach (string guid in catalogs)
            {
                var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (catalog == null) continue;
                catalog.SetItems(items);
                EditorUtility.SetDirty(catalog);
            }
        }
        #endregion

        #region SafeName - 파일 이름으로 바꾸기
        /// <summary>
        /// 이름의 공백과 파일 이름에 쓸 수 없는 글자를 _로 바꾼다. ImportRows가 새 에셋의 파일 이름을 만들 때 호출한다.
        /// </summary>
        private static string SafeName(string name)
        {
            foreach (char bad in Path.GetInvalidFileNameChars()) name = name.Replace(bad, '_');
            return name.Replace(' ', '_');
        }
        #endregion
    }
}
