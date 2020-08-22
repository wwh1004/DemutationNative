using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using ControlFlow.Native.Blocks;
using ControlFlow.Native.Infrastructure;
using Iced.Intel;

namespace DemutationNative {
	internal static unsafe class Program2 {
		public static void MainImpl() {
			IntPtr p;

			IcedFeatures.Initialize();

			FileMap.Mmap(Settings.FilePath, true, out p, out _);
			List<BasicBlock> basicBlocks = BlockParser.Parse((byte*)p + Settings.FunctionRVA, Settings.Bitness);
			BlockInliner.Inline(basicBlocks);
			for (int i = 0; i < basicBlocks.Count; i++)
				while (true) {
					bool isModified = false;
					InstructionList instructions = basicBlocks[i].Instructions;
					_counts = new int[instructions.Count];
					InstructionXref.Analyze(new InstructionXrefContext(basicBlocks[i], false, true, AddInstructionXref));
					for (int j = instructions.Count - 1; j >= 0; j--) {
						if (instructions[j].IsStackInstruction)
							continue;
						if (!CanRemove(instructions[j].Op0Kind))
							continue;
						if (!CanRemove(instructions[j].Op1Kind))
							continue;
						if (_counts[j] != 0)
							continue;
						Console.WriteLine(j + " " + instructions[j]);
						instructions.RemoveAt(j);
						isModified = true;

						bool CanRemove(OpKind _opKind) {
							switch (_opKind) {
							case OpKind.Register:
							case OpKind.Immediate8:
							case OpKind.Immediate8_2nd:
							case OpKind.Immediate16:
							case OpKind.Immediate32:
							case OpKind.Immediate64:
							case OpKind.Immediate8to16:
							case OpKind.Immediate8to32:
							case OpKind.Immediate8to64:
							case OpKind.Immediate32to64:
								return true;
							default:
								return false;
							}
						}
					}
					if (!isModified)
						break;
				}
			FileMap.Dispose(p);

			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.Run(new FlowGraphForm {
				BasicBlocks = basicBlocks
			});

			Console.ReadKey(true);
		}

		private static int[] _counts;

		private static void AddInstructionXref(BasicBlock source, int sourceIndex, BasicBlock target, int targetIndex, IOpVariable opVariable, OpAccess opAccess, int version) {
			if (target is null || sourceIndex == targetIndex)
				return;
			_counts[targetIndex]++;
		}

		//private static ulong _lastSourceIP;

		//private static void AddInstructionXref_Info(BasicBlock source, int sourceIndex, BasicBlock target, int targetIndex, IOpVariable opVariable, OpAccess opAccess, int version) {
		//	if (target is null)
		//		return;
		//	ref Instruction sourceInstruction = ref source.Instructions[sourceIndex];
		//	ref Instruction targetInstruction = ref target.Instructions[targetIndex];
		//	if (_lastSourceIP != sourceInstruction.IP) {
		//		_lastSourceIP = sourceInstruction.IP;
		//		Console.WriteLine($"{sourceInstruction.IP:X8} {sourceInstruction}");
		//	}
		//	Console.WriteLine($"	{targetInstruction.IP:X8} {targetInstruction}");
		//}
	}
}
