using System.Collections.Generic;
using LitJson;
using UnityEngine;
using ZeroWalker.Core.Model;

namespace ZeroWalker.Framework.Content
{
    /// <summary>
    /// 内容数据入口：从 Resources/Content/data/*.json 读取数值，转成 Core 层的 GameContent。
    /// 只在首次访问时读取，之后复用同一份对象；改完 JSON 想立即生效可调用 Reload()。
    /// </summary>
    public static class ContentLoader
    {
        /// <summary>相对 Resources 的目录。</summary>
        private const string Root = "Content/data/";

        private const string TextResourcePath = "Content/i18n/ui";

        private static GameContent _current;

        private static Dictionary<string, string> _uiText;

        public static GameContent Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Load();
                }

                return _current;
            }
        }

        public static void Reload()
        {
            _current = null;
            _uiText = null;
        }

        /// <summary>
        /// 读取 ui.csv 的中文列。当前项目只启用中文；表里保留 en 列供以后切换语言。
        /// 找不到 key 时返回 key 本身并告警，避免界面出现空字符串。
        /// </summary>
        public static string GetText(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            if (_uiText == null)
            {
                _uiText = LoadText(TextResourcePath);
            }

            if (_uiText.TryGetValue(key, out var text))
            {
                return text;
            }

            Debug.LogWarning("[Content] ui.csv 缺少文案 key：" + key);
            return key;
        }

        /// <summary>一次性读取全部内容文件；任一段失败则沿用该段内置默认值并报错。</summary>
        private static GameContent Load()
        {
            var content = new GameContent();
            content.player = Read("player", content.player);
            content.input = Read("input", content.input);
            content.bullet = Read("bullet", content.bullet);
            content.target = Read("target", content.target);
            content.camera = Read("camera", content.camera);
            content.arena = Read("arena", content.arena);
            content.enemies = Read("enemies", content.enemies);
            content.effects = Read("effects", content.effects);
            content.animation = Read("animation", content.animation);
            content.muzzle = Read("muzzle", content.muzzle);
            content.assets = Read("assets", content.assets);
            content.ui = Read("ui", content.ui);
            content.spawn = Read("spawn", content.spawn);

            var problems = content.Validate();
            for (var i = 0; i < problems.Count; i++)
            {
                Debug.LogError("[Content] 数值不合法：" + problems[i]);
            }

            return content;
        }

        /// <summary>
        /// 按 assets.json 里登记的相对 Resources 路径加载预制体。
        /// 运行时刷怪必须走这里，业务代码不直接 Resources.Load。
        /// </summary>
        /// <summary>
        /// 按面板类名读取 Resources/UI 下的同名预制体。
        /// UI_Manager 只认识面板对象，不直接碰 Resources。
        /// </summary>
        public static GameObject LoadPanelPrefab(string panelName)
        {
            return LoadPrefab("UI/" + panelName);
        }

        public static GameObject LoadPrefab(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                Debug.LogError("[Content] 预制体路径为空");
                return null;
            }

            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
            {
                Debug.LogError("[Content] Resources 里找不到预制体：" + resourcePath);
            }

            return prefab;
        }

        private static Dictionary<string, string> LoadText(string resourcePath)
        {
            var result = new Dictionary<string, string>();
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
            {
                Debug.LogError("[Content] 缺少 Resources/" + resourcePath + ".csv，文案改回 key 显示");
                return result;
            }

            var lines = asset.text.Split(
                new[] { "\r\n", "\n", "\r" },
                System.StringSplitOptions.RemoveEmptyEntries);

            // 第一行固定是表头 key,zh,en。
            for (var i = 1; i < lines.Length; i++)
            {
                var cells = SplitCsvLine(lines[i]);
                if (cells.Count < 2)
                {
                    continue;
                }

                var textKey = cells[0].Trim();
                if (textKey.Length == 0)
                {
                    continue;
                }

                result[textKey] = cells[1];
            }

            return result;
        }

        /// <summary>最小 CSV 拆分：支持双引号包裹与 "" 转义，足以覆盖文案表。</summary>
        private static List<string> SplitCsvLine(string line)
        {
            var cells = new List<string>();
            var cell = new System.Text.StringBuilder();
            var inQuotes = false;

            for (var i = 0; i < line.Length; i++)
            {
                var character = line[i];
                if (character == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (character == ',' && !inQuotes)
                {
                    cells.Add(cell.ToString());
                    cell.Clear();
                }
                else
                {
                    cell.Append(character);
                }
            }

            cells.Add(cell.ToString());
            return cells;
        }

        private static T Read<T>(string fileName, T fallback) where T : class
        {
            var asset = Resources.Load<TextAsset>(Root + fileName);
            if (asset == null)
            {
                Debug.LogError("[Content] 缺少 Resources/" + Root + fileName + ".json，改用内置默认值");
                return fallback;
            }

            try
            {
                var parsed = JsonMapper.ToObject<T>(asset.text);
                if (parsed != null)
                {
                    return parsed;
                }

                Debug.LogError("[Content] " + fileName + ".json 解析结果为空，改用内置默认值");
            }
            catch (System.Exception exception)
            {
                Debug.LogError("[Content] " + fileName + ".json 解析失败：" + exception.Message + "，改用内置默认值");
            }

            return fallback;
        }
    }
}
