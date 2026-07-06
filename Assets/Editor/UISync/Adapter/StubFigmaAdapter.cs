using System.Collections.Generic;
using MLBB.UISync.Builder;
using MLBB.UISync.Schema;
using Schema = MLBB.UISync.Schema;

namespace MLBB.UISync.Adapter
{
    /// <summary>
    /// Figma 侧 IBuilderAdapter 的 C# 桩实现。真实 Figma 工作在 TS 插件（Tools/FigmaUISync/），
    /// 此类仅用于：1) Builder 在 Unity 内无 Figma 时可单测；2) 占位注册避免 AdapterFactory 空缺。
    /// 它把构建过程记录为内存节点树，可断言 Builder 行为正确性。
    /// </summary>
    public sealed class StubFigmaAdapter : IBuilderAdapter
    {
        /// <summary>桩节点，镜像构建出的结构供测试断言。</summary>
        public sealed class StubNode
        {
            public string Name;
            public UINodeKind Kind;
            public Schema.Metadata Metadata;
            public List<StubNode> Children = new List<StubNode>();
        }

        public readonly StubNode Root = new StubNode();
        private StubNode _cursor;

        public StubFigmaAdapter() { _cursor = Root; }

        public object CreateContainer(UINode node, object parentHandle, BuildCtx ctx)
        {
            var n = new StubNode { Name = node.Name, Kind = node.Kind };
            Attach(parentHandle, n);
            _cursor = n;
            return n;
        }

        public object CreateImage(ImageNode node, object parentHandle, BuildCtx ctx)
        {
            var n = new StubNode { Name = node.Name, Kind = UINodeKind.Image };
            Attach(parentHandle, n);
            return n;
        }

        public object CreateText(TextNode node, object parentHandle, BuildCtx ctx)
        {
            var n = new StubNode { Name = node.Name, Kind = UINodeKind.Text };
            Attach(parentHandle, n);
            return n;
        }

        public void ApplyRootWidget(UINode node, object rootHandle, BuildCtx ctx)
        {
            // 桩实现：root-* widget 记为根节点的子节点，供断言其被搬运
            var p = rootHandle as StubNode;
            if (p != null && node != null)
                p.Children.Add(new StubNode { Name = node.Name, Kind = node.Kind });
        }

        public void ApplyMetadata(object rootHandle, Schema.Metadata metadata)
        {
            var n = rootHandle as StubNode;
            if (n != null) n.Metadata = metadata;
        }

        public void ApplyComponent(object rootHandle, Schema.ComponentNode compNode)
        {
            // 桩实现：Figma 无 NGUI 组件概念，仅记录组件类型
            var n = rootHandle as StubNode;
            if (n != null && n.Metadata == null && compNode != null)
                n.Metadata = compNode.Metadata;
        }

        public object GetRootHandle() { return Root; }

        private void Attach(object parentHandle, StubNode n)
        {
            if (parentHandle == null)
            {
                Root.Children.Add(n);
            }
            else
            {
                var p = parentHandle as StubNode;
                if (p != null) p.Children.Add(n);
                else Root.Children.Add(n);
            }
        }
    }
}
