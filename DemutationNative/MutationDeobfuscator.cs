using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ControlFlow.Native.Blocks;
using ControlFlow.Native.Infrastructure;
using Iced.Intel;

namespace DemutationNative {
	/// <summary>
	/// 辅助分析指令，比如call指令，我们需要特殊处理
	/// </summary>
	/// <param name="sender"></param>
	/// <param name="instructions"></param>
	/// <param name="index"></param>
	/// <param name="registerMarks"></param>
	/// <param name="rflagsBitMarks"></param>
	/// <returns></returns>
	internal delegate void InstructionAnalysisHandler(MutationDeobfuscator sender, InstructionList instructions, int index, bool[] registerMarks, ref RflagsBits rflagsBitMarks);

	/// <summary>
	/// 处理被识别的垃圾指令，返回 <see langword="false"/> 保留当前指令，返回 <see langword="true"/> 移除当前指令
	/// </summary>
	/// <param name="sender"></param>
	/// <param name="instructions"></param>
	/// <param name="index"></param>
	/// <returns></returns>
	internal delegate bool JunkInstructionHandler(MutationDeobfuscator sender, InstructionList instructions, int index);

	internal sealed class MutationDeobfuscator {
		private readonly List<BasicBlock> _basicBlocks;
		private readonly int _bitness;
		private readonly InstructionInfoFactory _instructionInfoFactory;
		private InstructionAnalysisHandler _instructionAnalysisHandler;
		private JunkInstructionHandler _junkInstructionHandler;
		private int _junkCount;

		/// <summary>
		/// 位数
		/// </summary>
		public int Bitness => _bitness;

		/// <summary>
		/// 辅助分析指令
		/// </summary>
		public InstructionAnalysisHandler InstructionAnalysisHandler {
			get => _instructionAnalysisHandler;
			set => _instructionAnalysisHandler = value;
		}

		/// <summary>
		/// 处理被识别的垃圾指令
		/// </summary>
		public JunkInstructionHandler JunkInstructionHandler {
			get => _junkInstructionHandler;
			set => _junkInstructionHandler = value;
		}

		/// <summary>
		/// 构造器
		/// </summary>
		/// <param name="basicBlocks"></param>
		/// <param name="bitness"></param>
		public MutationDeobfuscator(List<BasicBlock> basicBlocks, int bitness) {
			if (basicBlocks is null)
				throw new ArgumentNullException(nameof(basicBlocks));
			switch (bitness) {
			case 16:
			case 32:
			case 64:
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(bitness));
			}

			_basicBlocks = basicBlocks;
			_bitness = bitness;
			_instructionInfoFactory = new InstructionInfoFactory();
		}

		/// <summary>
		/// 反混淆
		/// </summary>
		/// <returns></returns>
		public int Deobfuscate() {
			foreach (BasicBlock basicBlock in _basicBlocks)
				basicBlock.PushExtraData(new BlockInfo());
			BlockXref.Analyze(_basicBlocks, AddXref);
			foreach (BasicBlock basicBlock in _basicBlocks) {
				bool[] registerMarks;
				RflagsBits rflagsBitMarks;

				if (!(basicBlock.FallThrough is null))
					// 反向清理，从最后一个基本块开始
					continue;
				registerMarks = new bool[(int)Register.TR7 + 1]; // state为true表示寄存器是空闲的，即被完全覆盖了
				rflagsBitMarks = 0; // 位为1表示标志位是空闲的
				Deobfuscate(basicBlock, registerMarks, ref rflagsBitMarks);
			}
			foreach (BasicBlock basicBlock in _basicBlocks)
				basicBlock.PopExtraData();
			return _junkCount;
		}

		private static void AddXref(BasicBlock source, BasicBlock target) {
			List<BasicBlock> dereferences;

			dereferences = target.PeekExtraData<BlockInfo>().Dereferences;
			if (!dereferences.Contains(source))
				dereferences.Add(source);
		}

		private void Deobfuscate(BasicBlock basicBlock, bool[] registerMarks, ref RflagsBits rflagsBitMarks) {
			BlockInfo blockInfo;

			blockInfo = basicBlock.PeekExtraData<BlockInfo>();
			if (blockInfo.IsVisited)
				return;
			blockInfo.IsVisited = true;
			for (int i = basicBlock.Instructions.Count - 1; i >= 0; i--)
				DeobfuscateImpl(basicBlock.Instructions, i, registerMarks, ref rflagsBitMarks);
			if (blockInfo.Dereferences.Count == 0) {
			}
			else if (blockInfo.Dereferences.Count == 1)
				Deobfuscate(blockInfo.Dereferences[0], registerMarks, ref rflagsBitMarks);
			else {
				bool[] currentRegisterMarks;
				RflagsBits currentRflagsBitMarks;

				currentRegisterMarks = new bool[registerMarks.Length];
				Buffer.BlockCopy(registerMarks, 0, currentRegisterMarks, 0, registerMarks.Length);
				currentRflagsBitMarks = rflagsBitMarks;
				for (int i = 0; i < blockInfo.Dereferences.Count; i++) {
					BasicBlock dereference;

					dereference = blockInfo.Dereferences[i];
					Deobfuscate(dereference, registerMarks, ref rflagsBitMarks);
					if (i != blockInfo.Dereferences.Count - 1) {
						Buffer.BlockCopy(currentRegisterMarks, 0, registerMarks, 0, currentRegisterMarks.Length);
						rflagsBitMarks = currentRflagsBitMarks;
					}
				}
			}
		}

		private void DeobfuscateImpl(InstructionList instructions, int index, bool[] registerMarks, ref RflagsBits rflagsBitMarks) {
			ref Instruction instruction = ref instructions[index];
			InstructionInfo instructionInfo;

			instructionInfo = _instructionInfoFactory.GetInfo(in instruction);
			if (instruction.FlowControl == FlowControl.Next && !instruction.IsStackInstruction && !instructionInfo.GetUsedMemory().Any()) {
				// 有内存读取的，要分析，但是不要移除，vmp暂时不会插入内存相关指令
				RflagsBits rflagsBits;

				foreach (Register register in GetWrittenRegisters(instructionInfo))
					if (!registerMarks[(int)register])
						goto analyze;
				// 如果是垃圾指令并且写入了寄存器，那么写入的寄存器都是空闲寄存器
				rflagsBits = instruction.RflagsModified;
				if (rflagsBits != RflagsBits.None)
					if ((rflagsBitMarks & rflagsBits) != rflagsBits)
						goto analyze;
				// 如果是垃圾指令并且修改了标志位，那么修改的标志位都是空闲标志位
				if (_junkInstructionHandler is null ? true : _junkInstructionHandler.Invoke(this, instructions, index)) {
					instructions.RemoveAt(index);
					_junkCount++;
					return;
				}
			}
		analyze:
			foreach (Register register in GetWrittenRegisters(instructionInfo))
				foreach (Register overlap in AnalyzeWrittenOverlap(register))
					registerMarks[(int)overlap] = true;
			foreach (Register register in GetReadRegisters(instructionInfo))
				foreach (Register overlap in AnalyzeReadOverlap(register))
					registerMarks[(int)overlap] = false;
			// 寄存器分析
			rflagsBitMarks |= instruction.RflagsModified;
			rflagsBitMarks &= ~instruction.RflagsRead;
			// 标志位分析
			_instructionAnalysisHandler?.Invoke(this, instructions, index, registerMarks, ref rflagsBitMarks);
		}

		/// <summary>
		/// 获取被读取的寄存器
		/// </summary>
		/// <param name="instructionInfo"></param>
		/// <returns></returns>
		public IEnumerable<Register> GetReadRegisters(InstructionInfo instructionInfo) {
			foreach (UsedRegister usedRegister in instructionInfo.GetUsedRegisters())
				switch (usedRegister.Access) {
				case OpAccess.Read:
				case OpAccess.CondRead:
				case OpAccess.ReadWrite:
				case OpAccess.ReadCondWrite:
					if (IsAnalyzableRegister(usedRegister.Register))
						yield return usedRegister.Register;
					break;
				}
		}

		/// <summary>
		/// 获取被写入的寄存器
		/// </summary>
		/// <param name="instructionInfo"></param>
		/// <returns></returns>
		public IEnumerable<Register> GetWrittenRegisters(InstructionInfo instructionInfo) {
			foreach (UsedRegister usedRegister in instructionInfo.GetUsedRegisters())
				switch (usedRegister.Access) {
				case OpAccess.Write:
				case OpAccess.CondWrite:
				case OpAccess.ReadWrite:
				case OpAccess.ReadCondWrite:
					if (IsAnalyzableRegister(usedRegister.Register))
						yield return usedRegister.Register;
					break;
				}
		}

		/// <summary>
		/// 是否为可分析的寄存器
		/// </summary>
		/// <param name="register"></param>
		/// <returns></returns>
		public bool IsAnalyzableRegister(Register register) {
			switch (_bitness) {
			case 16:
				return (Register.AL <= register && register <= Register.BH) ||
					(Register.AX <= register && register <= Register.DI);
			case 32:
				return (Register.AL <= register && register <= Register.BH) ||
					(Register.AX <= register && register <= Register.DI) ||
					(Register.EAX <= register && register <= Register.EDI) ||
					(Register.XMM0 <= register && register <= Register.BND3) ||
					(Register.ST0 <= register && register <= Register.TR7);
			case 64:
				return (Register.AL <= register && register <= Register.R15) ||
					(Register.XMM0 <= register && register <= Register.BND3) ||
					(Register.ST0 <= register && register <= Register.TR7);
			default:
				throw new ArgumentOutOfRangeException(nameof(_bitness));
			}
		}

		/// <summary>
		/// 分析读取寄存器覆盖
		/// </summary>
		/// <param name="register"></param>
		/// <returns></returns>
		public IEnumerable<Register> AnalyzeReadOverlap(Register register) {
			bool x32l;
			bool x32h_x64l;

			switch (register) {
			case Register.AL: // 1 | al ax eax | 64bit: rax
			case Register.CL:
			case Register.DL:
			case Register.BL:
				x32l = true;
				x32h_x64l = true;
				break;
			case Register.AH: // 5 | ah ax eax | 64bit: rax
			case Register.CH:
			case Register.DH:
			case Register.BH:
				x32l = false;
				x32h_x64l = true;
				register -= 4;
				break;
			case Register.SPL: // 9 | 64bit: spl sp esp rsp
			case Register.BPL:
			case Register.SIL:
			case Register.DIL:
			case Register.R8L:
			case Register.R9L:
			case Register.R10L:
			case Register.R11L:
			case Register.R12L:
			case Register.R13L:
			case Register.R14L:
			case Register.R15L:
				Debug.Assert(_bitness == 64);
				x32l = false;
				x32h_x64l = _bitness == 64;
				register -= 4;
				break;
			case Register.AX: // 21 | al ah ax eax | 64bit: rax
			case Register.CX:
			case Register.DX:
			case Register.BX:
				x32l = true;
				x32h_x64l = true;
				register -= 20;
				break;
			case Register.SP: // 25 | sp esp | 64bit: spl rsp
			case Register.BP:
			case Register.SI:
			case Register.DI:
				x32l = false;
				x32h_x64l = _bitness == 64;
				register -= 20;
				break;
			case Register.R8W: // 29 | 64bit: r8l r8w r8d r8
			case Register.R9W:
			case Register.R10W:
			case Register.R11W:
			case Register.R12W:
			case Register.R13W:
			case Register.R14W:
			case Register.R15W:
				Debug.Assert(_bitness == 64);
				x32l = false;
				x32h_x64l = true;
				register -= 20;
				break;
			case Register.EAX: // 37 | al ah ax eax | 64bit: rax
			case Register.ECX:
			case Register.EDX:
			case Register.EBX:
				Debug.Assert(_bitness == 32 || _bitness == 64);
				x32l = true;
				x32h_x64l = true;
				register -= 36;
				break;
			case Register.ESP: // 41 | sp esp | 64bit: spl rsp
			case Register.EBP:
			case Register.ESI:
			case Register.EDI:
				Debug.Assert(_bitness == 32 || _bitness == 64);
				x32l = false;
				x32h_x64l = _bitness == 64;
				register -= 36;
				break;
			case Register.R8D: // 45 | 64bit: r8l r8w r8d r8
			case Register.R9D:
			case Register.R10D:
			case Register.R11D:
			case Register.R12D:
			case Register.R13D:
			case Register.R14D:
			case Register.R15D:
				Debug.Assert(_bitness == 64);
				x32l = false;
				x32h_x64l = true;
				register -= 36;
				break;
			case Register.RAX: // 53 | 64bit: al ah ax eax rax
			case Register.RCX:
			case Register.RDX:
			case Register.RBX:
				Debug.Assert(_bitness == 64);
				x32l = true;
				x32h_x64l = true;
				register -= 52;
				break;
			case Register.RSP: // 57 | 64bit: sp esp spl rsp
			case Register.RBP:
			case Register.RSI:
			case Register.RDI:
			case Register.R8:
			case Register.R9:
			case Register.R10:
			case Register.R11:
			case Register.R12:
			case Register.R13:
			case Register.R14:
			case Register.R15:
				Debug.Assert(_bitness == 64);
				x32l = false;
				x32h_x64l = true;
				register -= 52;
				break;
			case Register.XMM0:
			case Register.XMM1:
			case Register.XMM2:
			case Register.XMM3:
			case Register.XMM4:
			case Register.XMM5:
			case Register.XMM6:
			case Register.XMM7:
			case Register.XMM8:
			case Register.XMM9:
			case Register.XMM10:
			case Register.XMM11:
			case Register.XMM12:
			case Register.XMM13:
			case Register.XMM14:
			case Register.XMM15:
			case Register.XMM16:
			case Register.XMM17:
			case Register.XMM18:
			case Register.XMM19:
			case Register.XMM20:
			case Register.XMM21:
			case Register.XMM22:
			case Register.XMM23:
			case Register.XMM24:
			case Register.XMM25:
			case Register.XMM26:
			case Register.XMM27:
			case Register.XMM28:
			case Register.XMM29:
			case Register.XMM30:
			case Register.XMM31:
			case Register.YMM0:
			case Register.YMM1:
			case Register.YMM2:
			case Register.YMM3:
			case Register.YMM4:
			case Register.YMM5:
			case Register.YMM6:
			case Register.YMM7:
			case Register.YMM8:
			case Register.YMM9:
			case Register.YMM10:
			case Register.YMM11:
			case Register.YMM12:
			case Register.YMM13:
			case Register.YMM14:
			case Register.YMM15:
			case Register.YMM16:
			case Register.YMM17:
			case Register.YMM18:
			case Register.YMM19:
			case Register.YMM20:
			case Register.YMM21:
			case Register.YMM22:
			case Register.YMM23:
			case Register.YMM24:
			case Register.YMM25:
			case Register.YMM26:
			case Register.YMM27:
			case Register.YMM28:
			case Register.YMM29:
			case Register.YMM30:
			case Register.YMM31:
			case Register.ZMM0:
			case Register.ZMM1:
			case Register.ZMM2:
			case Register.ZMM3:
			case Register.ZMM4:
			case Register.ZMM5:
			case Register.ZMM6:
			case Register.ZMM7:
			case Register.ZMM8:
			case Register.ZMM9:
			case Register.ZMM10:
			case Register.ZMM11:
			case Register.ZMM12:
			case Register.ZMM13:
			case Register.ZMM14:
			case Register.ZMM15:
			case Register.ZMM16:
			case Register.ZMM17:
			case Register.ZMM18:
			case Register.ZMM19:
			case Register.ZMM20:
			case Register.ZMM21:
			case Register.ZMM22:
			case Register.ZMM23:
			case Register.ZMM24:
			case Register.ZMM25:
			case Register.ZMM26:
			case Register.ZMM27:
			case Register.ZMM28:
			case Register.ZMM29:
			case Register.ZMM30:
			case Register.ZMM31:
			case Register.K0:
			case Register.K1:
			case Register.K2:
			case Register.K3:
			case Register.K4:
			case Register.K5:
			case Register.K6:
			case Register.K7:
			case Register.BND0:
			case Register.BND1:
			case Register.BND2:
			case Register.BND3:
			case Register.ST0:
			case Register.ST1:
			case Register.ST2:
			case Register.ST3:
			case Register.ST4:
			case Register.ST5:
			case Register.ST6:
			case Register.ST7:
			case Register.MM0:
			case Register.MM1:
			case Register.MM2:
			case Register.MM3:
			case Register.MM4:
			case Register.MM5:
			case Register.MM6:
			case Register.MM7:
			case Register.TR0:
			case Register.TR1:
			case Register.TR2:
			case Register.TR3:
			case Register.TR4:
			case Register.TR5:
			case Register.TR6:
			case Register.TR7:
				Debug.Assert(_bitness == 32 || _bitness == 64);
				yield return register;
				yield break;
			default:
				Debug.Assert(false, "不应该执行到这里，因为这些寄存器不应该被分析");
				yield return register;
				yield break;
			}
			if (x32l)
				yield return register; // ?l
			if (x32h_x64l)
				yield return register + 4; // ?h
			yield return register + 20; // ?x
			if (_bitness == 32) {
				yield return register + 36; // e?x
			}
			else if (_bitness == 64) {
				yield return register + 36; // e?x
				yield return register + 52; // r?x
			}
			yield break;
		}

		/// <summary>
		/// 分析写入寄存器覆盖
		/// </summary>
		/// <param name="register"></param>
		/// <returns></returns>
		public IEnumerable<Register> AnalyzeWrittenOverlap(Register register) {
			Register registerOriginal;
			bool x32l;
			bool x32h_x64l;

			registerOriginal = register;
			switch (register) {
			case Register.AL: // 1 | al ax eax | 64bit: rax
			case Register.CL:
			case Register.DL:
			case Register.BL:
				x32l = true;
				x32h_x64l = true;
				break;
			case Register.AH: // 5 | ah ax eax | 64bit: rax
			case Register.CH:
			case Register.DH:
			case Register.BH:
				x32l = false;
				x32h_x64l = true;
				register -= 4;
				break;
			case Register.SPL: // 9 | 64bit: spl sp esp rsp
			case Register.BPL:
			case Register.SIL:
			case Register.DIL:
			case Register.R8L:
			case Register.R9L:
			case Register.R10L:
			case Register.R11L:
			case Register.R12L:
			case Register.R13L:
			case Register.R14L:
			case Register.R15L:
				Debug.Assert(_bitness == 64);
				x32l = false;
				x32h_x64l = _bitness == 64;
				register -= 4;
				break;
			case Register.AX: // 21 | al ah ax eax | 64bit: rax
			case Register.CX:
			case Register.DX:
			case Register.BX:
				x32l = true;
				x32h_x64l = true;
				register -= 20;
				break;
			case Register.SP: // 25 | sp esp | 64bit: spl rsp
			case Register.BP:
			case Register.SI:
			case Register.DI:
				x32l = false;
				x32h_x64l = _bitness == 64;
				register -= 20;
				break;
			case Register.R8W: // 29 | 64bit: r8l r8w r8d r8
			case Register.R9W:
			case Register.R10W:
			case Register.R11W:
			case Register.R12W:
			case Register.R13W:
			case Register.R14W:
			case Register.R15W:
				Debug.Assert(_bitness == 64);
				x32l = false;
				x32h_x64l = true;
				register -= 20;
				break;
			case Register.EAX: // 37 | al ah ax eax | 64bit: rax
			case Register.ECX:
			case Register.EDX:
			case Register.EBX:
				Debug.Assert(_bitness == 32 || _bitness == 64);
				x32l = true;
				x32h_x64l = true;
				register -= 36;
				break;
			case Register.ESP: // 41 | sp esp | 64bit: spl rsp
			case Register.EBP:
			case Register.ESI:
			case Register.EDI:
				Debug.Assert(_bitness == 32 || _bitness == 64);
				x32l = false;
				x32h_x64l = _bitness == 64;
				register -= 36;
				break;
			case Register.R8D: // 45 | 64bit: r8l r8w r8d r8
			case Register.R9D:
			case Register.R10D:
			case Register.R11D:
			case Register.R12D:
			case Register.R13D:
			case Register.R14D:
			case Register.R15D:
				Debug.Assert(_bitness == 64);
				x32l = false;
				x32h_x64l = true;
				register -= 36;
				break;
			case Register.RAX: // 53 | 64bit: al ah ax eax rax
			case Register.RCX:
			case Register.RDX:
			case Register.RBX:
				Debug.Assert(_bitness == 64);
				x32l = true;
				x32h_x64l = true;
				register -= 52;
				break;
			case Register.RSP: // 57 | 64bit: sp esp spl rsp
			case Register.RBP:
			case Register.RSI:
			case Register.RDI:
			case Register.R8:
			case Register.R9:
			case Register.R10:
			case Register.R11:
			case Register.R12:
			case Register.R13:
			case Register.R14:
			case Register.R15:
				Debug.Assert(_bitness == 64);
				x32l = false;
				x32h_x64l = true;
				register -= 52;
				break;
			case Register.XMM0:
			case Register.XMM1:
			case Register.XMM2:
			case Register.XMM3:
			case Register.XMM4:
			case Register.XMM5:
			case Register.XMM6:
			case Register.XMM7:
			case Register.XMM8:
			case Register.XMM9:
			case Register.XMM10:
			case Register.XMM11:
			case Register.XMM12:
			case Register.XMM13:
			case Register.XMM14:
			case Register.XMM15:
			case Register.XMM16:
			case Register.XMM17:
			case Register.XMM18:
			case Register.XMM19:
			case Register.XMM20:
			case Register.XMM21:
			case Register.XMM22:
			case Register.XMM23:
			case Register.XMM24:
			case Register.XMM25:
			case Register.XMM26:
			case Register.XMM27:
			case Register.XMM28:
			case Register.XMM29:
			case Register.XMM30:
			case Register.XMM31:
			case Register.YMM0:
			case Register.YMM1:
			case Register.YMM2:
			case Register.YMM3:
			case Register.YMM4:
			case Register.YMM5:
			case Register.YMM6:
			case Register.YMM7:
			case Register.YMM8:
			case Register.YMM9:
			case Register.YMM10:
			case Register.YMM11:
			case Register.YMM12:
			case Register.YMM13:
			case Register.YMM14:
			case Register.YMM15:
			case Register.YMM16:
			case Register.YMM17:
			case Register.YMM18:
			case Register.YMM19:
			case Register.YMM20:
			case Register.YMM21:
			case Register.YMM22:
			case Register.YMM23:
			case Register.YMM24:
			case Register.YMM25:
			case Register.YMM26:
			case Register.YMM27:
			case Register.YMM28:
			case Register.YMM29:
			case Register.YMM30:
			case Register.YMM31:
			case Register.ZMM0:
			case Register.ZMM1:
			case Register.ZMM2:
			case Register.ZMM3:
			case Register.ZMM4:
			case Register.ZMM5:
			case Register.ZMM6:
			case Register.ZMM7:
			case Register.ZMM8:
			case Register.ZMM9:
			case Register.ZMM10:
			case Register.ZMM11:
			case Register.ZMM12:
			case Register.ZMM13:
			case Register.ZMM14:
			case Register.ZMM15:
			case Register.ZMM16:
			case Register.ZMM17:
			case Register.ZMM18:
			case Register.ZMM19:
			case Register.ZMM20:
			case Register.ZMM21:
			case Register.ZMM22:
			case Register.ZMM23:
			case Register.ZMM24:
			case Register.ZMM25:
			case Register.ZMM26:
			case Register.ZMM27:
			case Register.ZMM28:
			case Register.ZMM29:
			case Register.ZMM30:
			case Register.ZMM31:
			case Register.K0:
			case Register.K1:
			case Register.K2:
			case Register.K3:
			case Register.K4:
			case Register.K5:
			case Register.K6:
			case Register.K7:
			case Register.BND0:
			case Register.BND1:
			case Register.BND2:
			case Register.BND3:
			case Register.ST0:
			case Register.ST1:
			case Register.ST2:
			case Register.ST3:
			case Register.ST4:
			case Register.ST5:
			case Register.ST6:
			case Register.ST7:
			case Register.MM0:
			case Register.MM1:
			case Register.MM2:
			case Register.MM3:
			case Register.MM4:
			case Register.MM5:
			case Register.MM6:
			case Register.MM7:
			case Register.TR0:
			case Register.TR1:
			case Register.TR2:
			case Register.TR3:
			case Register.TR4:
			case Register.TR5:
			case Register.TR6:
			case Register.TR7:
				Debug.Assert(_bitness == 32 || _bitness == 64);
				yield return register;
				yield break;
			default:
				Debug.Assert(false, "不应该执行到这里，因为这些寄存器不应该被分析");
				yield return register;
				yield break;
			}
			if (x32l)
				yield return register; // ?l
			if (register + 4 > registerOriginal)
				yield break;
			if (x32h_x64l)
				yield return register + 4; // ?h
			if (register + 20 > registerOriginal)
				yield break;
			yield return register + 20; // ?x
			if (_bitness == 32) {
				if (register + 36 > registerOriginal)
					yield break;
				yield return register + 36; // e?x
			}
			else if (_bitness == 64) {
				if (register + 36 > registerOriginal)
					yield break;
				yield return register + 36; // e?x
				if (register + 52 > registerOriginal)
					yield break;
				yield return register + 52; // r?x
			}
			yield break;
		}

		private sealed class BlockInfo {
			private readonly List<BasicBlock> _dereferences;
			private bool _isVisited;

			public List<BasicBlock> Dereferences => _dereferences;

			public bool IsVisited {
				get => _isVisited;
				set => _isVisited = value;
			}

			public BlockInfo() {
				_dereferences = new List<BasicBlock>();
			}
		}
	}
}
