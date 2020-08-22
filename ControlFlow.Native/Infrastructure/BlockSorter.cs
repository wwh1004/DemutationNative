using System;
using System.Collections.Generic;
using System.Diagnostics;
using ControlFlow.Native.Blocks;

namespace ControlFlow.Native.Infrastructure {
	/// <summary>
	/// 基本块排序器（有“副作用”，会清除未引用的基本块）
	/// </summary>
	public static class BlockSorter {
		/// <summary>
		/// 为所有基本块采用宽度优先进行全部排序 TODO: 换算法
		/// </summary>
		/// <param name="basicBlocks"></param>
		public static void Sort(List<BasicBlock> basicBlocks) {
			if (basicBlocks is null)
				throw new ArgumentNullException(nameof(basicBlocks));

			Stack<BasicBlock> stack;
			HashSet<BasicBlock> visiteds;

			stack = new Stack<BasicBlock>();
			visiteds = new HashSet<BasicBlock>();
			stack.Push(basicBlocks[0]);
			basicBlocks.Clear();
			do {
				BasicBlock[] adjacencies;

				adjacencies = stack.ToArray();
				stack.Clear();
				for (int i = adjacencies.Length - 1; i >= 0; i--) {
					BasicBlock adjacency;

					adjacency = adjacencies[i];
					if (visiteds.Contains(adjacency))
						continue;
					basicBlocks.Add(adjacency);
					visiteds.Add(adjacency);
					if (!(adjacency.SwitchTargets is null)) {
						Debug.Assert(false, "TODO");
						for (int j = adjacency.SwitchTargets.Count - 1; j >= 0; j--)
							stack.Push(adjacency.SwitchTargets[j]);
					}
					if (adjacency.HasConditionalTarget)
						stack.Push(adjacency.ConditionalTarget);
					if (adjacency.HasFallThrough)
						stack.Push(adjacency.FallThrough);
				}
			} while (stack.Count > 0);
		}
	}
}
