using System;
using System.Collections.Generic;
using System.Diagnostics;
using ControlFlow.Native.Blocks;
using Iced.Intel;

namespace ControlFlow.Native.Infrastructure {
	/// <summary>
	/// 解码指令到控制流
	/// </summary>
	public static unsafe class BlockParser {
		/// <summary>
		/// 解码
		/// </summary>
		/// <param name="p"></param>
		/// <param name="bitness"></param>
		/// <param name="decoderOptions"></param>
		/// <returns></returns>
		public static List<BasicBlock> Parse(void* p, int bitness, DecoderOptions decoderOptions = DecoderOptions.NoInvalidCheck) {
			if (p == null)
				throw new ArgumentNullException(nameof(p));

			List<BasicBlock> basicBlocks;
			List<(ulong IP, uint ByteLength)> basicBlockRanges;
			Dictionary<ulong, (BasicBlock BasicBlock, ulong? FallThroughIP, ulong? ConditionalTargetIP)> basicBlockMaps;
			CodeReaderImpl reader;
			Decoder decoder;
			Stack<ulong> entryPoints;

			basicBlocks = new List<BasicBlock>();
			basicBlockRanges = new List<(ulong IP, uint Length)>();
			// 基本块分析存在2种特殊情况
			// 1. 先分析出了一个基本块，后来有指令会跳转进入这个基本块内部
			// 2. 先分析出了一个基本块，后来有另一个基本块包含了这个基本块
			basicBlockMaps = new Dictionary<ulong, (BasicBlock BasicBlock, ulong? FallThroughIP, ulong? ConditionalTargetIP)>();
			reader = new CodeReaderImpl(p);
			decoder = Decoder.Create(bitness, reader, decoderOptions);
			entryPoints = new Stack<ulong>();
			entryPoints.Push((ulong)p);
			do {
				ulong ip;
				uint byteLength;
				Instruction instruction;
				BranchType branchType;
				ulong? fallThroughIP;
				ulong? conditionalTargetIP;

				ip = entryPoints.Pop();
				for (int i = 0; i < basicBlockRanges.Count; i++) {
					(ulong IP, uint ByteLength) range;

					range = basicBlockRanges[i];
					if (ip == range.IP)
						// 跳过已经分析过的基本块
						goto analyzeNextEntryPoint;
					if (range.IP < ip && ip < range.IP + range.ByteLength) {
						// 处理特殊情况1，ip在已经分析出的基本块中，分割基本块
						BasicBlock savedBasicBlock;
						ulong? savedFallThroughIP;
						ulong? savedConditionalTargetIP;

						(savedBasicBlock, savedFallThroughIP, savedConditionalTargetIP) = basicBlockMaps[range.IP];
						basicBlockRanges.Add((ip, range.ByteLength - (uint)(ip - range.IP)));
						basicBlockMaps[ip] = (new BasicBlock(ip) { BranchType = savedBasicBlock.BranchType }, savedFallThroughIP, savedConditionalTargetIP);
						// 创建新基本块信息
						basicBlockRanges[i] = (range.IP, (uint)(ip - range.IP));
						basicBlockMaps[range.IP] = (savedBasicBlock, ip, null);
						savedBasicBlock.BranchType = BranchType.Unconditional;
						// 更新老基本块信息
						goto analyzeNextEntryPoint;
					}
				}
				reader.Address = (void*)ip;
				decoder.IP = ip;
				byteLength = 0;
				while (true) {
					decoder.Decode(out instruction);
					byteLength += (uint)instruction.ByteLength;
					switch (instruction.FlowControl) {
					case FlowControl.Next:
					case FlowControl.Call:
					case FlowControl.IndirectCall:
					case FlowControl.XbeginXabortXend:
						if (basicBlockMaps.ContainsKey(ip + byteLength)) {
							// 处理特殊情况2
							branchType = BranchType.Unconditional;
							fallThroughIP = ip + byteLength;
							conditionalTargetIP = null;
							goto addBasicBlockInfo;
						}
						continue;
					case FlowControl.UnconditionalBranch:
					case FlowControl.IndirectBranch:
					case FlowControl.ConditionalBranch:
					case FlowControl.Return:
					case FlowControl.Interrupt:
						goto analyzeBranches;
					case FlowControl.Exception:
						throw new InvalidOperationException("存在无法解码的指令");
					default:
						throw new ArgumentOutOfRangeException(nameof(Instruction.FlowControl));
					}
				}
			analyzeBranches:
				branchType = 0;
				fallThroughIP = null;
				conditionalTargetIP = null;
				switch (instruction.Op0Kind) {
				case OpKind.Register:
					if (instruction.FlowControl == FlowControl.Return || instruction.FlowControl == FlowControl.Interrupt) {
						// ret特殊处理
						branchType = BranchType.Indirect;
						break;
					}
					Debug.Assert(false, "TODO: FlowControl.IndirectBranch - OpKind.Register");
					break;
				case OpKind.NearBranch16:
				case OpKind.NearBranch32:
				case OpKind.NearBranch64:
					switch (instruction.FlowControl) {
					case FlowControl.UnconditionalBranch:
						branchType = BranchType.Unconditional;
						fallThroughIP = instruction.NearBranchTarget;
						break;
					case FlowControl.IndirectBranch:
						branchType = BranchType.Indirect;
						fallThroughIP = instruction.NearBranchTarget;
						break;
					case FlowControl.ConditionalBranch:
						branchType = BranchType.Conditional;
						fallThroughIP = instruction.NextIP;
						conditionalTargetIP = instruction.NearBranchTarget;
						break;
					default:
						throw new ArgumentOutOfRangeException(nameof(Instruction.FlowControl));
					}
					break;
				case OpKind.FarBranch16:
				case OpKind.FarBranch32:
					Debug.Assert(false, "TODO: FlowControl.IndirectBranch - OpKind.FarBranchXX");
					break;
				case OpKind.Immediate8:
				case OpKind.Immediate8_2nd:
				case OpKind.Immediate16:
				case OpKind.Immediate32:
				case OpKind.Immediate64:
					if (instruction.Mnemonic == Mnemonic.Ret) {
						// ret特殊处理
						branchType = BranchType.Indirect;
						break;
					}
					Debug.Assert(false, "TODO: FlowControl.IndirectBranch - OpKind.ImmediateXX");
					break;
				case OpKind.Memory64:
				case OpKind.Memory:
					Debug.Assert(false, "TODO: FlowControl.IndirectBranch - OpKind.Memory/OpKind.Memory64");
					break;
				default:
					throw new ArgumentOutOfRangeException(nameof(Instruction.Op0Kind));
				}
				if (fallThroughIP.HasValue)
					entryPoints.Push(fallThroughIP.Value);
				if (conditionalTargetIP.HasValue)
					entryPoints.Push(conditionalTargetIP.Value);
				// 分析分支
			addBasicBlockInfo:
				basicBlockRanges.Add((ip, byteLength));
				basicBlockMaps.Add(ip, (new BasicBlock(ip) { BranchType = branchType }, fallThroughIP, conditionalTargetIP));
			analyzeNextEntryPoint:
				continue;
			} while (entryPoints.Count > 0);
			// 分析所有入口点
			foreach ((ulong ip, uint byteLength) in basicBlockRanges) {
				BasicBlock basicBlock;

				reader.Address = (void*)ip;
				decoder.IP = ip;
				basicBlock = basicBlockMaps[ip].BasicBlock;
				basicBlocks.Add(basicBlock);
				for (uint i = 0; i < byteLength;) {
					ref Instruction instruction = ref basicBlock.Instructions.AllocUninitializedElement();

					decoder.Decode(out instruction);
					i += (uint)instruction.ByteLength;
				}
				switch (basicBlock.BranchInstruction.FlowControl) {
				case FlowControl.Next:
				case FlowControl.Call:
				case FlowControl.IndirectCall:
				case FlowControl.Interrupt:
				case FlowControl.XbeginXabortXend:
					// 这些情况是有指令会跳转到一个基本块中间，导致基本块被分割，被分割的基本块不会以分支指令结尾，我们要手动添加
					basicBlock.Instructions.Add(Instruction.CreateBranch(bitness == 32 ? Code.Jmp_rel32_32 : Code.Jmp_rel32_64, basicBlock.BranchInstruction.NextIP));
					basicBlock.BranchInstruction.ByteLength = 5;
					basicBlock.BranchInstruction.IP = 0;
					break;
				}
			}
			// 创建所有基本块
			foreach (BasicBlock basicBlock in basicBlocks) {
				if (basicBlock.HasFallThrough || basicBlock.HasConditionalTarget) {
					ulong? fallThroughIP;
					ulong? conditionalTargetIP;

					(_, fallThroughIP, conditionalTargetIP) = basicBlockMaps[basicBlock.IP];
					if (basicBlock.HasFallThrough)
						basicBlock.FallThrough = basicBlockMaps[fallThroughIP.Value].BasicBlock;
					if (basicBlock.HasConditionalTarget)
						basicBlock.ConditionalTarget = basicBlockMaps[conditionalTargetIP.Value].BasicBlock;
				}
			}
			// 为所有基本块添加分支
			return basicBlocks;
		}

		private sealed class CodeReaderImpl : CodeReader {
			private byte* _p;

			public void* Address {
				get => _p;
				set => _p = (byte*)value;
			}

			public CodeReaderImpl(void* p) {
				_p = (byte*)p;
			}

			public override int ReadByte() {
				return *_p++;
			}
		}
	}
}
