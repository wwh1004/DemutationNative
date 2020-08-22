using System;
using System.Collections.Generic;
using System.Diagnostics;
using ControlFlow.Native.Blocks;

namespace ControlFlow.Native.Infrastructure {
	/// <summary>
	/// 基本块内联器
	/// </summary>
	public sealed class BlockInliner {
		private readonly List<BasicBlock> _basicBlocks;

		private BlockInliner(List<BasicBlock> basicBlocks) {
			_basicBlocks = basicBlocks;
		}

		/// <summary>
		/// 内联
		/// </summary>
		/// <param name="basicBlocks"></param>
		/// <returns></returns>
		public static bool Inline(List<BasicBlock> basicBlocks) {
			if (basicBlocks is null)
				throw new ArgumentNullException(nameof(basicBlocks));

			bool result;

			foreach (BasicBlock basicBlock in basicBlocks)
				basicBlock.PushExtraData(new BlockInfo());
			BlockXref.Analyze(basicBlocks, AddXref);
			// 我们需要分析出所有块间的引用关系之后才能彻底完成内联
			result = new BlockInliner(basicBlocks).Inline();
			foreach (BasicBlock basicBlock in basicBlocks)
				basicBlock.PopExtraData();
			return result;
		}

		private static void AddXref(BasicBlock source, BasicBlock target) {
			List<BasicBlock> references;
			List<BasicBlock> dereferences;

			references = source.PeekExtraData<BlockInfo>().References;
			if (!references.Contains(target))
				references.Add(target);
			dereferences = target.PeekExtraData<BlockInfo>().Dereferences;
			if (!dereferences.Contains(source))
				dereferences.Add(source);
		}

		private bool Inline() {
			bool isModified;
			bool next;

			if (_basicBlocks.Count < 2)
				return false;
			isModified = FixEntryBlockIfBrUnOnly();
			// 如果作用域的入口是空块，我们特殊处理
			do {
				for (int i = 1; i < _basicBlocks.Count; i++) {
					// 跳过入口块，这段代码处理不了入口块
					BasicBlock target;
					BlockInfo targetInfo;

					target = _basicBlocks[i];
					// target代表可能可以被合并的块
					targetInfo = target.PeekExtraData<BlockInfo>();
					if (CanInline(target, targetInfo)) {
						UpdateReferencesOfDereferences(target, targetInfo);
						// 更新target反向引用的引用
						UpdateDereferencesOfReferences(target, targetInfo);
						// 更新target引用的反向引用
						targetInfo.IsInlined = true;
					}
				}
				next = _basicBlocks.RemoveAll(t => t.PeekExtraData<BlockInfo>().IsInlined) != 0;
				if (next)
					isModified = true;
			} while (next);
			return isModified;
		}

		private static bool CanInline(BasicBlock target, BlockInfo targetInfo) {
			if (target.IsEmpty && target.BranchType == BranchType.Unconditional) {
				// 空的br跳转块，可以无条件合并
				return true;
			}
			else {
				BasicBlock dereference;

				if (targetInfo.Dereferences.Count != 1)
					// 当target只被一个块引用时才可以被内联
					return false;
				dereference = targetInfo.Dereferences[0];
				// 引用当前块的块必须为基本块，并且最后一条指令为br
				return dereference.BranchType == BranchType.Unconditional;
			}
		}

		private static void UpdateReferencesOfDereferences(BasicBlock target, BlockInfo targetInfo) {
			foreach (BasicBlock dereference in targetInfo.Dereferences) {
				if (dereference.BranchType == BranchType.Unconditional) {
					// br无条件跳转，直接内联基本块
					dereference.Instructions.RemoveAt(dereference.Instructions.Count - 1);
					for (int i = 0; i < target.Instructions.Count; i++)
						dereference.Instructions.Add(in target.Instructions[i]);
					dereference.BranchType = target.BranchType;
					dereference.FallThrough = target.FallThrough;
					dereference.ConditionalTarget = target.ConditionalTarget;
					dereference.SwitchTargets = target.SwitchTargets;
				}
				else {
					// 要逐个判断哪里使用了target
					if (dereference.FallThrough == target)
						dereference.FallThrough = target.FallThrough;
					if (dereference.ConditionalTarget == target)
						dereference.ConditionalTarget = target.FallThrough;
					if (!(dereference.SwitchTargets is null)) {
						Debug.Assert(false, "暂时没有代码处理switch");
						for (int j = 0; j < dereference.SwitchTargets.Count; j++)
							if (dereference.SwitchTargets[j] == target) {
								dereference.SwitchTargets[j] = target.FallThrough;
							}
					}
				}
				ListReplace(dereference.PeekExtraData<BlockInfo>().References, target, targetInfo.References);
				// 将target反向引用的引用中的target换成target的引用
			}
		}

		private static void UpdateDereferencesOfReferences(BasicBlock target, BlockInfo targetInfo) {
			foreach (BasicBlock reference in targetInfo.References)
				ListReplace(reference.PeekExtraData<BlockInfo>().Dereferences, target, targetInfo.Dereferences);
			// 将target引用的反向引用中的target换成target的反向引用
		}

		private static void ListReplace<T>(List<T> list, T oldItem, List<T> newItems) {
			if (newItems.Count > 1) {
				list.Remove(oldItem);
				foreach (T newItem in newItems)
					if (!list.Contains(newItem))
						list.Add(newItem);
			}
			else if (newItems.Count == 1) {
				for (int i = 0; i < list.Count; i++)
					if (ReferenceEquals(list[i], oldItem))
						list[i] = newItems[0];
			}
		}

		private bool FixEntryBlockIfBrUnOnly() {
			if (!IsBrUnOnly(_basicBlocks[0]))
				return false;

			BasicBlock entryBlock;
			BasicBlock fallThrough;

			entryBlock = _basicBlocks[0];
			fallThrough = GetNonBrUnOnlyFallThrough(entryBlock);
			_basicBlocks[_basicBlocks.IndexOf(fallThrough)] = entryBlock;
			_basicBlocks[0] = fallThrough;
			// 我们只交换入口基本块和br-only最终到达的块的位置
			return true;
		}

		private static bool IsBrUnOnly(BasicBlock basicBlock) {
			return basicBlock.IsEmpty && basicBlock.BranchType == BranchType.Unconditional;
		}

		private static BasicBlock GetNonBrUnOnlyFallThrough(BasicBlock basicBlock) {
			return (IsBrUnOnly(basicBlock) && basicBlock.HasFallThrough) ? GetNonBrUnOnlyFallThrough(basicBlock.FallThrough) : basicBlock;
		}

		private sealed class BlockInfo {
			private readonly List<BasicBlock> _references;
			private readonly List<BasicBlock> _dereferences;
			private bool _isInlined;

			public List<BasicBlock> References => _references;

			public List<BasicBlock> Dereferences => _dereferences;

			public bool IsInlined {
				get => _isInlined;
				set => _isInlined = value;
			}

			public BlockInfo() {
				_references = new List<BasicBlock>();
				_dereferences = new List<BasicBlock>();
			}
		}
	}
}
