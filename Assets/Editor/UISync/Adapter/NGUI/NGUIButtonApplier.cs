using UnityEngine;
using Newtonsoft.Json.Linq;
using MLBB.UISync.Adapter;
using MLBB.UISync.Schema;

namespace MLBB.UISync.Adapter.NGUI
{
    /// <summary>
    /// Button 组件的 NGUI 专家：把根节点 BoxCollider / UIButton / UIButtonScale 配置与
    /// ComponentNode.Props 互译。这是「Button 语义」在源侧的唯一承载点。新增组件
    /// （Input/Dialog/Card）新增同类 Applier 并注册到 ComponentApplierRegistry，不改
    /// NGUIAdapter/Builder/Schema。
    ///
    /// 说明：实际项目 button 预制体根节点会同时挂 BoxCollider + UIButton + UIButtonScale
    /// （如 m_Button_Mid01）。三者字段（状态色/状态 sprite/缩放）均为预制件作者态数据——
    /// 导出走 PrefabUtility.LoadPrefabContents 读资产默认值，不是被运行时 tween 污染的实例——
    /// 必须完整同步，否则回导入的按钮会丢失点击视觉反馈。
    /// tweenTarget（UIButton 为 GameObject，UIButtonScale 为 Transform）不纳入 Props：
    /// 两者在 Awake/Start 中对 null tweenTarget 均自解析为自身（gameObject/transform），
    /// 当前仅支持 tweenTarget 指向按钮自身根节点的场景，留空即可在导入后自动补全，
    /// 无需额外记录引用关系。
    /// 子节点（background UISprite / label UILabel）由 NGUISourceReader 读为
    /// ImageNode/TextNode，随子树正常同步。
    /// </summary>
    public sealed class NGUIButtonApplier : IComponentApplier
    {
        public const string Type = "Button";
        public string ComponentType { get { return Type; } }

        public bool Detect(GameObject root)
        {
            if (root == null) return false;
            // 项目通用 button prefab 特征：名字 m_Button_* / Button_* 前缀 + 根节点挂 BoxCollider。
            // 双信号交叉避免单凭 BoxCollider（太通用）或单凭名字（容器误判）误识别。
            if (root.GetComponent<BoxCollider>() == null) return false;
            string name = root.name;
            if (name == null) return false;
            return name.StartsWith("m_Button") || name.StartsWith("Button");
        }

        // ───────── 读：NGUI → Props ─────────

        public void Read(GameObject root, System.Collections.Generic.Dictionary<string, JToken> props)
        {
            BoxCollider col = root.GetComponent<BoxCollider>();
            if (col != null)
                props["boxColliderSize"] = new JObject { { "w", col.size.x }, { "h", col.size.y }, { "d", col.size.z } };

            UIButton btn = root.GetComponent<UIButton>();
            if (btn != null)
            {
                props["hoverColor"] = JToken.FromObject(NGUIFieldIO.ToSchema(btn.hover));
                props["pressedColor"] = JToken.FromObject(NGUIFieldIO.ToSchema(btn.pressed));
                props["disabledColor"] = JToken.FromObject(NGUIFieldIO.ToSchema(btn.disabledColor));
                props["duration"] = btn.duration;
                props["hoverSprite"] = btn.hoverSprite;
                props["pressedSprite"] = btn.pressedSprite;
                props["disabledSprite"] = btn.disabledSprite;
                props["pixelSnap"] = btn.pixelSnap;
                props["dragHighlight"] = btn.dragHighlight;
            }

            UIButtonScale scale = root.GetComponent<UIButtonScale>();
            if (scale != null)
            {
                props["scaleHover"] = new JObject { { "x", scale.hover.x }, { "y", scale.hover.y }, { "z", scale.hover.z } };
                props["scalePressed"] = new JObject { { "x", scale.pressed.x }, { "y", scale.pressed.y }, { "z", scale.pressed.z } };
                props["scaleDuration"] = scale.duration;
            }
        }

        // ───────── 写：Props → NGUI（子节点已构建后调用） ─────────

        public void Apply(GameObject root, ComponentNode compNode)
        {
            var props = compNode.Props;
            if (props == null) return;

            // BoxCollider：缺失则补加（button 根必备）。size 按 Props 写回（含 z 维度 d）。
            BoxCollider col = root.GetComponent<BoxCollider>();
            if (col == null) col = root.AddComponent<BoxCollider>();
            JToken bs;
            if (props.TryGetValue("boxColliderSize", out bs) && bs != null)
            {
                float w = (float?)bs["w"] ?? col.size.x;
                float h = (float?)bs["h"] ?? col.size.y;
                float d = (float?)bs["d"] ?? col.size.z;
                col.size = new Vector3(w, h, d);
            }

            if (props.ContainsKey("hoverColor") || props.ContainsKey("duration"))
            {
                UIButton btn = root.GetComponent<UIButton>();
                if (btn == null) btn = root.AddComponent<UIButton>();

                JToken t;
                if (props.TryGetValue("hoverColor", out t) && t != null)
                    btn.hover = NGUIFieldIO.ToUnity(t.ToObject<SchemaColor>());
                if (props.TryGetValue("pressedColor", out t) && t != null)
                    btn.pressed = NGUIFieldIO.ToUnity(t.ToObject<SchemaColor>());
                if (props.TryGetValue("disabledColor", out t) && t != null)
                    btn.disabledColor = NGUIFieldIO.ToUnity(t.ToObject<SchemaColor>());
                if (props.TryGetValue("duration", out t) && t != null)
                    btn.duration = (float)t;
                if (props.TryGetValue("hoverSprite", out t) && t != null)
                    btn.hoverSprite = (string)t;
                if (props.TryGetValue("pressedSprite", out t) && t != null)
                    btn.pressedSprite = (string)t;
                if (props.TryGetValue("disabledSprite", out t) && t != null)
                    btn.disabledSprite = (string)t;
                if (props.TryGetValue("pixelSnap", out t) && t != null)
                    btn.pixelSnap = (bool)t;
                if (props.TryGetValue("dragHighlight", out t) && t != null)
                    btn.dragHighlight = (bool)t;
            }

            if (props.ContainsKey("scaleHover") || props.ContainsKey("scaleDuration"))
            {
                UIButtonScale scale = root.GetComponent<UIButtonScale>();
                if (scale == null) scale = root.AddComponent<UIButtonScale>();

                JToken t;
                if (props.TryGetValue("scaleHover", out t) && t != null)
                    scale.hover = new Vector3((float)t["x"], (float)t["y"], (float)t["z"]);
                if (props.TryGetValue("scalePressed", out t) && t != null)
                    scale.pressed = new Vector3((float)t["x"], (float)t["y"], (float)t["z"]);
                if (props.TryGetValue("scaleDuration", out t) && t != null)
                    scale.duration = (float)t;
            }
        }
    }
}
