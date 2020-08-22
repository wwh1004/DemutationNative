using System;
using System.Collections.Generic;
using ControlFlow.Native.Blocks;

namespace ControlFlow.Native.Infrastructure {
	/// <summary>
	/// 添加引用
	/// </summary>
	/// <param name="source">发生跳转的块</param>
	/// <param name="target">目标</param>
	public delegate void AddXrefCallback(BasicBlock source, BasicBlock target);

	/// <summary>
	/// 分析块直接的引用与反向引用关系
	/// </summary>
	public sealed class BlockXref {
		private readonly BasicBlock _basicBlock;
		private readonly IEnumerable<BasicBlock> _basicBlocks;
		private readonly AddXrefCallback _addXref;

		private BlockXref(BasicBlock basicBlock, AddXrefCallback addXref) {
			_basicBlock = basicBlock;
			_addXref = addXref;
		}

		private BlockXref(IEnumerable<BasicBlock> basicBlocks, AddXrefCallback addXref) {
			_basicBlocks = basicBlocks;
			_addXref = addXref;
		}

		/// <summary>
		/// 分析
		/// </summary>
		/// <param name="basicBlock"></param>
		/// <param name="addXref"></param>
		public static void Analyze(BasicBlock basicBlock, AddXrefCallback addXref) {
			if (basicBlock is null)
				throw new ArgumentNullException(nameof(basicBlock));
			if (addXref is null)
				throw new ArgumentNullException(nameof(addXref));

			new BlockXref(basicBlock, addXref).Analyze();
		}

		/// <summary>
		/// 分析
		/// </summary>
		/// <param name="basicBlocks"></param>
		/// <param name="addXref"></param>
		public static void Analyze(IEnumerable<BasicBlock> basicBlocks, AddXrefCallback addXref) {
			if (basicBlocks is null)
				throw new ArgumentNullException(nameof(basicBlocks));
			if (addXref is null)
				throw new ArgumentNullException(nameof(addXref));

			new BlockXref(basicBlocks, addXref).Analyze();
		}

		private void Analyze() {
			if (_basicBlock is null)
				foreach (BasicBlock basicBlock in _basicBlocks)
					Analyze(basicBlock);
			else
				Analyze(_basicBlock);
		}

		private void Analyze(BasicBlock basicBlock) {
			if (basicBlock.HasFallThrough)
				_addXref(basicBlock, basicBlock.FallThrough);
			if (basicBlock.HasConditionalTarget)
				_addXref(basicBlock, basicBlock.ConditionalTarget);
		}
	}
}
