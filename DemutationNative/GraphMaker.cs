using System;
using System.Collections.Generic;
using System.Text;
using ControlFlow.Native.Blocks;
using Microsoft.Msagl.Drawing;

namespace DemutationNative {
	public sealed class GraphMaker {
		private readonly static Color _fallThroughColor = Color.Red;
		private readonly static Color _conditionalTargetColor = Color.Green;
		private readonly IEnumerable<BasicBlock> _basicBlocks;
		private readonly Graph _graph;
		private readonly StringBuilder _buffer;

		public Graph Graph => _graph;

		public GraphMaker(IEnumerable<BasicBlock> basicBlocks) {
			if (basicBlocks == null)
				throw new ArgumentNullException(nameof(basicBlocks));

			_basicBlocks = basicBlocks;
			_graph = new Graph(Guid.NewGuid().ToString());
			_buffer = new StringBuilder();
		}

		public void Make() {
			foreach (BasicBlock basicBlock in _basicBlocks)
				OnBasicBlock(basicBlock);
		}

		private void OnBasicBlock(BasicBlock basicBlock) {
			StringBuilder branchInfo;
			string result;

			_buffer.Clear();
			Node basicBlockNode = _graph.AddNode(GetBlockIdString(basicBlock));
			basicBlockNode.Attr.LabelMargin = 20;
			basicBlockNode.Attr.FillColor = new Color(0x04, 0x04, 0x04);
			Label label = basicBlockNode.Label;
			label.FontColor = new Color(0xDC, 0xDC, 0xDC);
			label.FontName = "微软雅黑";
			label.FontSize = 18F;
			label.FontStyle = FontStyle.Bold;
			WriteLine("// " + GetBlockIdString(basicBlock) + (basicBlock.IsEmpty ? " (empty)" : string.Empty) + " | count:" + basicBlock.Instructions.Count);
			for (int i = 0; i < basicBlock.Instructions.Count - 1; i++)
				WriteLine($"{IPToString(basicBlock.Instructions[i].IP)} {basicBlock.Instructions[i]}");
			branchInfo = new StringBuilder();
			branchInfo.Append("// br:" + basicBlock.BranchInstruction.ToString());
			const int linewidth = 5;
			if (basicBlock.HasFallThrough) {
				branchInfo.Append(" | fallthrough:" + GetBlockIdString(basicBlock.FallThrough));

				var edge = _graph.AddEdge(GetBlockIdString(basicBlock), GetBlockIdString(basicBlock.FallThrough));
				edge.Attr.Color = _fallThroughColor;
				edge.Attr.LineWidth = linewidth;
				edge.Attr.ArrowheadLength = 100;
			}
			if (basicBlock.HasConditionalTarget) {
				branchInfo.Append(" | condtarget:" + GetBlockIdString(basicBlock.ConditionalTarget));

				var edge = _graph.AddEdge(GetBlockIdString(basicBlock), GetBlockIdString(basicBlock.ConditionalTarget));
				edge.Attr.Color = _conditionalTargetColor;
				edge.Attr.LineWidth = linewidth;
				edge.Attr.ArrowheadLength = 100;
			}
			WriteLine(branchInfo.ToString());
			result = _buffer.ToString(0, _buffer.Length - Environment.NewLine.Length);
			basicBlockNode.Attr.Shape = Shape.Box;
			basicBlockNode.LabelText = result;
		}

		private static string GetBlockIdString(BasicBlock basicBlock) {
			return "BLK_" + IPToString(basicBlock.IP);
		}

		private static string IPToString(ulong ip) {
			return ip.ToString(ip > uint.MaxValue ? "X16" : "X8");
		}

		private void WriteLine(string value) {
			_buffer.AppendLine(value);
		}
	}
}
