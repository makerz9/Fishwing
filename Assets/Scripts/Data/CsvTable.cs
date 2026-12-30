using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fishwing.Data
{
    /// <summary>
    /// CSV 글자를 표로 바꾼다. 첫 줄은 열 이름, 그 아래 한 줄이 데이터 하나다.
    /// 값은 열 이름으로 꺼내므로 표에서 열 순서를 바꾸거나 모르는 열을 더해도 된다.
    /// CsvDataImporter가 파일을 읽어 만들고, PlayerData와 FishWeaponData가 CsvRow에서 자기 값을 꺼내 간다.
    /// </summary>
    public class CsvTable
    {
        private readonly HashSet<string> columns = new HashSet<string>(); // 이 표에 있는 열 이름. 무슨 표인지 구분할 때 쓴다

        public List<CsvRow> Rows { get; } = new List<CsvRow>(); // 데이터 줄 목록. CsvDataImporter가 한 줄씩 에셋으로 만든다
        public List<string> Problems { get; } = new List<string>(); // 비었거나 잘못된 칸 설명. 다 모아서 한 번에 보여 주려고

        #region HasColumn - 열이 있는지
        /// <summary>
        /// 그 이름의 열이 있는지 알려 준다. CsvDataImporter가 플레이어 표인지 무기 표인지 구분할 때 호출한다.
        /// 이유: 파일 이름 대신 열을 보면 내려받은 파일 이름이 무엇이든 상관없다.
        /// </summary>
        public bool HasColumn(string column) => columns.Contains(Normalize(column));
        #endregion

        #region Parse - 글자를 표로 바꾸기
        /// <summary>
        /// CSV 전체 글자를 읽어 표를 만든다. CsvDataImporter가 파일마다 한 번 호출한다.
        /// 빈 줄은 건너뛰고, 칸이 모자란 줄은 빈칸으로 본다. 이유: 스프레드시트는 표 아래에 쉼표만 있는 빈 줄을 자주 남긴다.
        /// </summary>
        public static CsvTable Parse(string text)
        {
            var table = new CsvTable();
            List<string> header = null; // 열 이름 줄. 처음 나오는 빈 줄이 아닌 줄
            int lineNumber = 0; // 표에서 몇 번째 줄인지(1부터). 문제를 알릴 때 스프레드시트에서 찾기 쉽게
            foreach (List<string> cells in SplitCells(text))
            {
                lineNumber++;
                if (cells.TrueForAll(string.IsNullOrWhiteSpace)) continue;
                if (header == null)
                {
                    header = cells.ConvertAll(Normalize);
                    foreach (string column in header)
                        if (column != "" && !table.columns.Add(column))
                            table.Problems.Add($"{lineNumber}번째 줄: 열 이름 '{column}'이 두 번 나옵니다. 앞의 열만 씁니다.");
                    continue;
                }

                var values = new Dictionary<string, string>(); // 열 이름 → 칸의 글자
                for (int i = 0; i < header.Count; i++)
                    if (header[i] != "" && !values.ContainsKey(header[i]))
                        values.Add(header[i], i < cells.Count ? cells[i].Trim() : "");
                table.Rows.Add(new CsvRow(values, lineNumber, table.Problems));
            }
            return table;
        }
        #endregion

        #region Normalize - 열 이름 맞추기
        /// <summary>
        /// 열 이름에서 앞뒤 공백과 대괄호를 떼고 소문자로 바꾼다. 열을 등록할 때와 찾을 때 모두 거친다.
        /// 이유: 표의 [컨셉], Weight처럼 표기가 조금 달라도 같은 열로 찾게 한다.
        /// </summary>
        internal static string Normalize(string column) => column.Trim().Trim('[', ']').Trim().ToLowerInvariant();
        #endregion

        #region SplitCells - 줄과 칸으로 나누기
        /// <summary>
        /// 글자를 하나씩 읽어 줄마다 칸 목록으로 나눈다. Parse가 호출한다.
        /// string.Split(',')을 쓰지 않은 이유: 능력 설명처럼 쉼표나 줄바꿈이 든 칸은 CSV가 큰따옴표로 감싸는데, Split은 그 안의 쉼표까지 잘라 버린다.
        /// </summary>
        private static IEnumerable<List<string>> SplitCells(string text)
        {
            var cells = new List<string>(); // 지금 줄의 칸들
            var cell = new StringBuilder(); // 지금 읽는 칸의 글자
            bool quoted = false; // 큰따옴표 안인지. 안에서는 쉼표와 줄바꿈도 그냥 글자다
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c != '"') cell.Append(c);
                    else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } // 따옴표 두 개("")는 글자 " 하나라는 CSV 규칙
                    else quoted = false;
                }
                else if (c == '"' && cell.Length == 0) quoted = true;
                else if (c == ',') { cells.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n')
                {
                    cells.Add(cell.ToString());
                    cell.Clear();
                    yield return cells;
                    cells = new List<string>();
                }
                else if (c != '\r' && c != '\uFEFF') cell.Append(c); // 윈도우 줄바꿈의 \r과 파일 맨 앞의 표시 글자(BOM)는 버린다
            }
            if (cell.Length > 0 || cells.Count > 0) // 마지막 줄 끝에 줄바꿈이 없어도 빠뜨리지 않게
            {
                cells.Add(cell.ToString());
                yield return cells;
            }
        }
        #endregion
    }

    /// <summary>
    /// CSV 표의 한 줄. 열 이름으로 글자, 숫자, 종류를 꺼낸다.
    /// 칸이 비었거나 잘못됐으면 넘겨받은 원래 값(current)을 돌려주고 CsvTable.Problems에 적는다.
    /// </summary>
    public class CsvRow
    {
        private readonly Dictionary<string, string> values; // 열 이름 → 칸의 글자
        private readonly int lineNumber; // 표에서 몇 번째 줄인지. 문제를 알릴 때 쓴다
        private readonly List<string> problems; // 표와 같이 쓰는 문제 목록

        public CsvRow(Dictionary<string, string> values, int lineNumber, List<string> problems)
        {
            this.values = values;
            this.lineNumber = lineNumber;
            this.problems = problems;
        }

        #region GetText - 글자 꺼내기
        /// <summary>
        /// 칸의 글자를 그대로 준다. 열이 없으면 빈 글자다. 이름과 메모처럼 비어 있어도 되는 칸에 쓴다.
        /// </summary>
        public string GetText(string column) => values.TryGetValue(CsvTable.Normalize(column), out string text) ? text : "";
        #endregion

        #region GetInt, GetFloat - 숫자 꺼내기
        /// <summary>
        /// 칸을 숫자로 바꾼다. 비었거나 숫자가 아니면 current를 그대로 돌려준다. PlayerData와 FishWeaponData의 Apply가 호출한다.
        /// 0 대신 원래 값을 두는 이유: 표를 아직 다 못 채웠을 때 체력이나 이동 속도가 0이 되면 게임이 멈춘 것처럼 보인다.
        /// InvariantCulture를 쓰는 이유: 소수점을 쉼표로 쓰는 나라의 컴퓨터에서도 0.5를 똑같이 읽는다.
        /// </summary>
        public int GetInt(string column, int current)
        {
            if (!TryGetFilled(column, out string text)) return current;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)) return value;
            Report(column, $"'{text}'은 정수가 아닙니다");
            return current;
        }

        public float GetFloat(string column, float current)
        {
            if (!TryGetFilled(column, out string text)) return current;
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) return value;
            Report(column, $"'{text}'은 숫자가 아닙니다");
            return current;
        }
        #endregion

        #region GetEnum - 종류 꺼내기
        /// <summary>
        /// Blade, Mace 같은 글자를 enum으로 바꾼다. 대소문자는 가리지 않는다. FishWeaponData가 무기 계열을 읽을 때 쓴다.
        /// IsDefined까지 보는 이유: TryParse만 쓰면 "99" 같은 숫자도 통과한다.
        /// </summary>
        public T GetEnum<T>(string column, T current) where T : struct
        {
            if (!TryGetFilled(column, out string text)) return current;
            if (Enum.TryParse(text, true, out T value) && Enum.IsDefined(typeof(T), value)) return value;
            Report(column, $"'{text}'은 없는 종류입니다({string.Join(", ", Enum.GetNames(typeof(T)))} 중 하나)");
            return current;
        }
        #endregion

        #region TryGetFilled, Warn, Report - 빈칸 확인과 문제 적기
        /// <summary>
        /// 칸에 글자가 있으면 true. 열이 없거나 비었으면 문제로 적고 false. 위의 Get 함수들이 먼저 호출한다.
        /// </summary>
        private bool TryGetFilled(string column, out string text)
        {
            text = GetText(column);
            if (text != "") return true;
            Report(column, values.ContainsKey(CsvTable.Normalize(column)) ? "칸이 비어 있습니다" : "열이 표에 없습니다");
            return false;
        }

        /// <summary>값은 그대로 쓰지만 잘못 적은 것 같을 때 문제로 적는다. MaceSkill.Apply가 % 칸에 1을 적었는지 확인하고 호출한다.</summary>
        public void Warn(string column, string reason) => problems.Add($"{lineNumber}번째 줄 {column}: {reason}.");

        /// <summary>몇 번째 줄 어느 열이 왜 문제인지 적는다. 바로 멈추지 않는 이유: 잘못된 칸을 한 번에 다 보고 고치게.</summary>
        private void Report(string column, string reason) => problems.Add($"{lineNumber}번째 줄 {column}: {reason}. 원래 값을 그대로 둡니다.");
        #endregion
    }
}
