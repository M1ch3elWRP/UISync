using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Serializer
{
    /// <summary>
    /// Schema ↔ JSON 的唯一入口。所有 Importer/Exporter/MCP 工具都必须通过本类，
    /// 禁止自行用 JsonConvert 解析 Schema——这是「JSON 只在一处解析」铁律。
    /// 线格式：顶层 <c>{ "schemaVersion": 1, "root": ComponentNodeDto }</c>。
    /// 聚合格式（同级目录多 prefab 一起导出）：顶层 <c>{ "folderName": "...", "components": [envelope, ...] }</c>，
    /// `folderName` 供 Figma 插件把这批 prefab 分组挂到一个以文件夹名命名的 Frame 下、组内自动横向排列
    /// （见 `code.ts` 的 `parseChunk` 聚合分支 + `buildGroupFrame`）。
    /// </summary>
    public static class JsonSerializer
    {
        /// <summary>Schema 主版本；不匹配时 FromJson 拒绝。</summary>
        public const int SchemaVersion = 1;

        private static readonly JsonSerializerSettings _settings;

        static JsonSerializer()
        {
            _settings = new JsonSerializerSettings
            {
                Converters = { new UINodeConverter() },
                NullValueHandling = NullValueHandling.Ignore,
                Formatting = Formatting.Indented,
                // 不用 CamelCase resolver：[JsonProperty] 已显式给出稳定短名（r/g/b/kind...），
                // Newtonsoft 默认按成员声明顺序输出，保证 round-trip JSON 文本可比较。
            };
        }

        /// <summary>Schema ComponentNode → JSON 字符串。</summary>
        public static string ToJson(ComponentNode root)
        {
            if (root == null) throw new ArgumentNullException("root");
            var envelope = new JObject
            {
                { "schemaVersion", SchemaVersion },
                { "root", JToken.FromObject(root, Newtonsoft.Json.JsonSerializer.CreateDefault(_settings)) }
            };
            return envelope.ToString(Formatting.Indented);
        }

        /// <summary>多个 Schema ComponentNode + 所属文件夹名 → 单个 JSON 对象字符串：
        /// <c>{ "folderName": "...", "components": [ {schemaVersion, root}, ... ] }</c>。
        /// 调用方（`PrefabJsonExporter.ExportSelectedAggregated`）负责校验所有 root 来自同一目录，
        /// 本方法不做该校验——folderName 允许为空字符串（不分组，Figma 侧退化为散装横向排列）。</summary>
        public static string ToJsonAggregate(string folderName, IList<ComponentNode> roots)
        {
            if (roots == null) throw new ArgumentNullException("roots");
            var ser = Newtonsoft.Json.JsonSerializer.CreateDefault(_settings);
            var arr = new JArray();
            for (int i = 0; i < roots.Count; i++)
            {
                ComponentNode root = roots[i];
                if (root == null) continue;
                var envelope = new JObject
                {
                    { "schemaVersion", SchemaVersion },
                    { "root", JToken.FromObject(root, ser) }
                };
                arr.Add(envelope);
            }
            var aggregate = new JObject
            {
                { "folderName", folderName ?? "" },
                { "components", arr }
            };
            return aggregate.ToString(Formatting.Indented);
        }

        /// <summary>JSON 字符串 → Schema ComponentNode。校验 schemaVersion 主版本。</summary>
        public static ComponentNode FromJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                throw new ArgumentException("json 为空", "json");

            JObject envelope = JObject.Parse(json);
            int ver = (int?)envelope["schemaVersion"] ?? -1;
            if (ver != SchemaVersion)
                throw new InvalidOperationException(
                    "Schema 版本不匹配：期望 " + SchemaVersion + "，实际 " + ver);

            JToken rootToken = envelope["root"];
            if (rootToken == null)
                throw new InvalidOperationException("JSON 缺少 root 字段");

            var ser = Newtonsoft.Json.JsonSerializer.CreateDefault(_settings);
            return rootToken.ToObject<ComponentNode>(ser);
        }
    }
}
