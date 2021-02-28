using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using ControlFlow.Native.Blocks;
using Iced.Intel;

namespace ControlFlow.Native.Infrastructure {
	/// <summary>
	/// 基本块到指令列表的转换器
	/// </summary>
	public static unsafe class BlockDeparser {
		/// <summary>
		/// 转换
		/// </summary>
		/// <param name="basicBlocks"></param>
		/// <param name="p">写入后函数起始地址</param>
		/// <param name="bitness"></param>
		/// <param name="optimizeSize">优化大小</param>
		/// <returns></returns>
		public static byte[] Deparse(List<BasicBlock> basicBlocks, void* p, int bitness, bool optimizeSize = true) {
			using (MemoryStream buffer = new MemoryStream(4096)) {
				CodeWriter[] writers;
				InstructionBlock[] instructionBlocks;
				string errorMessage;

				basicBlocks = CloneBasicBlocks(basicBlocks);
				BlockSorter.Sort(basicBlocks);
				writers = new CodeWriter[basicBlocks.Count];
				instructionBlocks = new InstructionBlock[basicBlocks.Count];
				for (int i = 0; i < basicBlocks.Count; i++) {
					BasicBlock basicBlock;
					bool removeJmp;
					bool addJmp;

					basicBlock = basicBlocks[i];
					if (basicBlock.HasFallThrough) {
						bool directFallThrough = i != basicBlocks.Count - 1 && basicBlock.FallThrough == basicBlocks[i + 1];
						removeJmp = basicBlock.BranchType == BranchType.Unconditional && directFallThrough;
						// 如果FallThrough是下一个基本块，要添加jmp
						addJmp = !optimizeSize || (basicBlock.BranchType != BranchType.Unconditional && !directFallThrough);
						// 如果FallThrough不是下一个基本块，跳转不是无条件跳转，要添加jmp
					}
					else {
						removeJmp = false;
						addJmp = false;
					}
					if (basicBlock.Instructions[0].IP != basicBlock.IP) {
						// 之前移除了，添加个nop，防止跳转指令出错
						Instruction instruction;

						instruction = Instruction.Create(Code.Nopd);
						instruction.ByteLength = 1;
						instruction.IP = basicBlock.IP;
						basicBlock.Instructions.Insert(0, instruction);
					}
					for (int j = 0; j < basicBlock.Instructions.Count; j++) {
						ref Instruction instruction = ref basicBlock.Instructions[j];

						Debug.Assert(0 < instruction.ByteLength && instruction.ByteLength <= 15);
					}
					if (removeJmp) {
						Debug.Assert(basicBlock.BranchInstruction.Mnemonic == Mnemonic.Jmp);
						basicBlock.Instructions.RemoveAt(basicBlock.Instructions.Count - 1);
					}
					if (addJmp) {
						basicBlock.Instructions.Add(Instruction.CreateBranch(bitness == 32 ? Code.Jmp_rel32_32 : Code.Jmp_rel32_64, basicBlock.FallThrough.IP));
						basicBlock.BranchInstruction.ByteLength = 5;
						basicBlock.BranchInstruction.IP = 0;
					}
				}
				if (optimizeSize) {
					ulong ip;

					ip = (ulong)p;
					for (int i = 0; i < basicBlocks.Count; i++) {
						BasicBlock basicBlock;
						CodeSizerImpl sizer;

						basicBlock = basicBlocks[i];
						sizer = new CodeSizerImpl();
						writers[i] = sizer;
						instructionBlocks[i] = new InstructionBlock(sizer, basicBlock.Instructions, ip);
						ip += PreGetBlockSize(basicBlock.Instructions, ip, bitness);
					}
					if (!BlockEncoder.TryEncode(bitness, instructionBlocks, out errorMessage))
						throw new InvalidOperationException(errorMessage);
					ip = (ulong)p;
					for (int i = 0; i < basicBlocks.Count; i++) {
						BasicBlock basicBlock;
						CodeWriterImpl writer;

						basicBlock = basicBlocks[i];
						writer = new CodeWriterImpl(buffer, (uint)(ip - (ulong)p)) {
							MaxCapacity = ((CodeSizerImpl)writers[i]).Size
						};
						writers[i] = writer;
						instructionBlocks[i] = new InstructionBlock(writer, basicBlock.Instructions, ip);
						ip += writer.MaxCapacity;
					}
				}
				else {
					ulong ip;

					ip = (ulong)p;
					for (int i = 0; i < basicBlocks.Count; i++) {
						BasicBlock basicBlock;
						CodeWriterImpl writer;

						basicBlock = basicBlocks[i];
						writer = new CodeWriterImpl(buffer, (uint)(ip - (ulong)p)) {
							MaxCapacity = PreGetBlockSize(basicBlock.Instructions, ip, bitness)
						};
						writers[i] = writer;
						instructionBlocks[i] = new InstructionBlock(writer, basicBlock.Instructions, ip);
						ip += writer.MaxCapacity;
					}
				}
				if (!BlockEncoder.TryEncode(bitness, instructionBlocks, out errorMessage))
					throw new InvalidOperationException(errorMessage);
				foreach (CodeWriterImpl writer in writers) {
					Debug.Assert(!optimizeSize || writer.Position == writer.MaxCapacity);
					// 启用大小优化后，不应该还有字节需要填充
					for (uint j = writer.Position; j < writer.MaxCapacity; j++) {
						buffer.Position = writer.BlockOffset + j;
						buffer.WriteByte(0xCC);
					}
				}
				return buffer.ToArray();
			}
		}

		private static List<BasicBlock> CloneBasicBlocks(List<BasicBlock> basicBlocks1) {
			List<BasicBlock> basicBlocks2;

			basicBlocks2 = new List<BasicBlock>(basicBlocks1.Count);
			foreach (BasicBlock basicBlock1 in basicBlocks1) {
				BasicBlock basicBlock2;

				basicBlock2 = new BasicBlock(basicBlock1.IP) {
					BranchType = basicBlock1.BranchType
				};
				basicBlock2.Instructions.AddRange(basicBlock1.Instructions);
				basicBlocks2.Add(basicBlock2);
			}
			for (int i = 0; i < basicBlocks1.Count; i++) {
				BasicBlock basicBlock1;
				BasicBlock basicBlock2;

				basicBlock1 = basicBlocks1[i];
				basicBlock2 = basicBlocks2[i];
				if (basicBlock1.HasFallThrough)
					basicBlock2.FallThrough = basicBlocks2[basicBlocks1.IndexOf(basicBlock1.FallThrough)];
				if (basicBlock1.HasConditionalTarget)
					basicBlock2.ConditionalTarget = basicBlocks2[basicBlocks1.IndexOf(basicBlock1.ConditionalTarget)];
				if (!(basicBlock1.SwitchTargets is null)) {
					List<BasicBlock> switchTargets2;

					switchTargets2 = new List<BasicBlock>(basicBlock1.SwitchTargets.Count);
					foreach (BasicBlock switchTarget1 in basicBlock1.SwitchTargets)
						switchTargets2.Add(basicBlocks2[basicBlocks1.IndexOf(switchTarget1)]);
					basicBlock2.SwitchTargets = switchTargets2;
				}
			}
			return basicBlocks2;
		}

		private static uint PreGetBlockSize(InstructionList instructions, ulong ip, int bitness) {
			CodeSizerImpl sizer;
			string errorMessage;

			sizer = new CodeSizerImpl();
			if (!BlockEncoder.TryEncode(bitness, new InstructionBlock(sizer, instructions, ip), out errorMessage))
				throw new InvalidOperationException(errorMessage);
			return sizer.Size;
		}

		private sealed class CodeSizerImpl : CodeWriter {
			private uint _size;

			public uint Size {
				get => _size;
				set => _size = value;
			}

			public override void WriteByte(byte value) {
				_size++;
			}
		}

		private sealed class CodeWriterImpl : CodeWriter {
			private readonly MemoryStream _buffer;
			private readonly uint _blockOffset;
			private uint _maxCapacity;
			private uint _position;

			public uint BlockOffset => _blockOffset;

			public uint MaxCapacity {
				get => _maxCapacity;
				set => _maxCapacity = value;
			}

			public uint Position {
				get => _position;
				set => _position = value;
			}

			public CodeWriterImpl(MemoryStream buffer, uint blockOffset) {
				_buffer = buffer;
				_blockOffset = blockOffset;
			}

			public override void WriteByte(byte value) {
				if (_position >= _maxCapacity)
					throw new InvalidOperationException();
				_buffer.Position = _blockOffset + _position;
				_buffer.WriteByte(value);
				_position++;
			}
		}
	}
}
