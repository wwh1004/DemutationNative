using System;
using System.Collections.Generic;
using ControlFlow.Native.Blocks;
using Iced.Intel;

namespace ControlFlow.Native.Infrastructure {
	/// <summary>
	/// 添加指令引用
	/// </summary>
	/// <param name="source">存在引用的基本块</param>
	/// <param name="sourceIndex">存在引用的指令索引</param>
	/// <param name="target">被引用的基本块（如果为 <see langword="null"/> 表示变量未被写入）</param>
	/// <param name="targetIndex">被引用的指令的索引</param>
	/// <param name="opVariable">引用的变量</param>
	/// <param name="opAccess">访问方式</param>
	/// <param name="version">控制流路径版本号</param>
	public delegate void AddInstructionXrefCallback(BasicBlock source, int sourceIndex, BasicBlock target, int targetIndex, IOpVariable opVariable, OpAccess opAccess, int version);

	/// <summary>
	/// 指令引用上下文
	/// </summary>
	public sealed class InstructionXrefContext {
		private readonly BasicBlock _basicBlock;
		private readonly bool _analyzeReferences;
		private readonly bool _analyzeAllPaths;
		private readonly AddInstructionXrefCallback _addInstructionXref;
		private readonly Dictionary<IOpVariable, (BasicBlock BasicBlock, int Index)> _xrefTargets;
		private readonly InstructionInfoFactory _instructionInfoFactory;
		private readonly Dictionary<BasicBlock, BlockInfo> _blockInfos;

		/// <summary>
		/// 要分析的基本块
		/// </summary>
		public BasicBlock BasicBlock => _basicBlock;

		/// <summary>
		/// 是否分析基本块引用的基本块
		/// </summary>
		public bool AnalyzeReferences => _analyzeReferences;

		/// <summary>
		/// 是否分析所有可能路径
		/// </summary>
		public bool AnalyzeAllPaths => _analyzeAllPaths;

		/// <summary>
		/// 添加引用回调方法
		/// </summary>
		public AddInstructionXrefCallback AddInstructionXref => _addInstructionXref;

		/// <summary>
		/// 最近一次写入变量的指令 BasicBlock 为 <see langword="null"/> 表示无写入
		/// </summary>
		internal Dictionary<IOpVariable, (BasicBlock BasicBlock, int Index)> XrefTargets => _xrefTargets;

		internal InstructionInfoFactory InstructionInfoFactory => _instructionInfoFactory;

		internal Dictionary<BasicBlock, BlockInfo> BlockInfos => _blockInfos;

		/// <summary>
		/// 构造器
		/// </summary>
		/// <param name="basicBlock">要分析的基本块</param>
		/// <param name="analyzeReferences">是否分析基本块引用的基本块</param>
		/// <param name="analyzeAllPaths">是否分析所有可能路径</param>
		/// <param name="addInstructionXref"></param>
		public InstructionXrefContext(BasicBlock basicBlock, bool analyzeReferences, bool analyzeAllPaths, AddInstructionXrefCallback addInstructionXref) {
			if (basicBlock is null)
				throw new ArgumentNullException(nameof(basicBlock));
			if (addInstructionXref is null)
				throw new ArgumentNullException(nameof(addInstructionXref));

			_basicBlock = basicBlock;
			_analyzeReferences = analyzeReferences;
			_analyzeAllPaths = analyzeAllPaths;
			_addInstructionXref = addInstructionXref;
			_xrefTargets = new Dictionary<IOpVariable, (BasicBlock BasicBlock, int Index)>();
			_instructionInfoFactory = new InstructionInfoFactory();
			_blockInfos = new Dictionary<BasicBlock, BlockInfo>();
		}

		internal BlockInfo GetBlockInfo(BasicBlock basicBlock) {
			BlockInfo blockInfo;

			if (!_blockInfos.TryGetValue(basicBlock, out blockInfo)) {
				blockInfo = new BlockInfo();
				_blockInfos[basicBlock] = blockInfo;
			}
			return blockInfo;
		}

		internal sealed class BlockInfo {
			private bool _isEntered;
			private int _version;

			public bool IsEntered {
				get => _isEntered;
				set => _isEntered = value;
			}

			public int Version {
				get => _version;
				set => _version = value;
			}
		}
	}

	/// <summary>
	/// 分析指令引用
	/// </summary>
	public static class InstructionXref {
		/// <summary>
		/// 分析
		/// </summary>
		/// <param name="context">上下文</param>
		public static void Analyze(InstructionXrefContext context) {
			if (context is null)
				throw new ArgumentNullException(nameof(context));

			Analyze(context.BasicBlock, context);
			context.XrefTargets.Clear();
			context.BlockInfos.Clear();
		}

		private static void Analyze(BasicBlock basicBlock, InstructionXrefContext context) {
			InstructionXrefContext.BlockInfo blockInfo;

			blockInfo = context.GetBlockInfo(basicBlock);
			if (blockInfo.IsEntered)
				return;
			blockInfo.IsEntered = true;
			for (int i = 0; i < basicBlock.Instructions.Count; i++) {
				ref Instruction instruction = ref basicBlock.Instructions[i];
				InstructionInfo instructionInfo;
				RflagsBits rflagsBits;

				if (instruction.IsStackInstruction) {
					// TODO: 添加栈指令支持
					//if (instruction.Mnemonic == Mnemonic.Ret) {
					//	RegisterOpVariable opVariable;
					//	(BasicBlock BasicBlock, int Index) target;

					//	opVariable = RegisterOpVariable.GetOpVariable(Register.EAX);
					//	context.XrefTargets.TryGetValue(opVariable, out target);
					//	context.AddInstructionXref(basicBlock, index, target.BasicBlock, target.Index, opVariable, OpAccess.Read, version);
					//	opVariable = RegisterOpVariable.GetOpVariable(Register.ESP);
					//	context.XrefTargets.TryGetValue(opVariable, out target);
					//	context.AddInstructionXref(basicBlock, index, target.BasicBlock, target.Index, opVariable, OpAccess.Read, version);
					//}
					continue; ;
				}
				instructionInfo = context.InstructionInfoFactory.GetInfo(in instruction);
				foreach (UsedRegister usedRegister in instructionInfo.GetUsedRegisters()) {
					RegisterOpVariable opVariable;

					if (!RegisterOpVariable.HasOpVariable(usedRegister.Register))
						// 跳过不能作为变量的寄存器
						continue;
					opVariable = RegisterOpVariable.GetOpVariable(usedRegister.Register);
					switch (usedRegister.Access) {
					case OpAccess.Write:
					case OpAccess.CondWrite:
					case OpAccess.ReadWrite:
					case OpAccess.ReadCondWrite:
						context.XrefTargets[opVariable] = (basicBlock, i);
						break;
					}
					switch (usedRegister.Access) {
					case OpAccess.Read:
					case OpAccess.CondRead:
					case OpAccess.ReadWrite:
					case OpAccess.ReadCondWrite: {
							(BasicBlock BasicBlock, int Index) target;

							context.XrefTargets.TryGetValue(opVariable, out target);
							context.AddInstructionXref(basicBlock, i, target.BasicBlock, target.Index, opVariable, usedRegister.Access, blockInfo.Version);
							break;
						}
					}
				}
				rflagsBits = instructionInfo.RflagsModified;
				for (int j = 0; j < 9; j++) {
					RflagsBits rflagsBit;

					rflagsBit = (RflagsBits)(1 << j);
					if ((rflagsBits & rflagsBit) == rflagsBit)
						context.XrefTargets[RflagsBitOpVariable.GetOpVariable(rflagsBit)] = (basicBlock, i);
				}
				rflagsBits = instructionInfo.RflagsRead;
				for (int j = 0; j < 9; j++) {
					RflagsBits rflagsBit;

					rflagsBit = (RflagsBits)(1 << j);
					if ((rflagsBits & rflagsBit) == rflagsBit) {
						RflagsBitOpVariable opVariable;
						(BasicBlock BasicBlock, int Index) target;

						opVariable = RflagsBitOpVariable.GetOpVariable(rflagsBit);
						context.XrefTargets.TryGetValue(opVariable, out target);
						context.AddInstructionXref(basicBlock, i, target.BasicBlock, target.Index, opVariable, OpAccess.Read, blockInfo.Version);
					}
				}
			}
			if (!context.AnalyzeReferences)
				return;
			if (basicBlock.HasFallThrough)
				Analyze(basicBlock.FallThrough, context);
			if (basicBlock.HasConditionalTarget)
				Analyze(basicBlock.ConditionalTarget, context);
			if (context.AnalyzeAllPaths) {
				// 如果分析所有路径，取消已经进入的标记，更新版本号
				blockInfo.IsEntered = false;
				blockInfo.Version++;
			}
		}
	}
}
