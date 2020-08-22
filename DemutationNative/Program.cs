using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ControlFlow.Native.Blocks;
using ControlFlow.Native.Infrastructure;
using Iced.Intel;
using Mdlib.PE;

namespace DemutationNative {
	internal static unsafe class Program {
		[STAThread]
		private static void Main() {
#if DEBUG
			switch (System.Diagnostics.Debugger.IsAttached ? 4 : int.Parse(Console.ReadLine())) {
			case 0:
				Settings.FilePath = "Mutation1.vmp.exe";
				Settings.FunctionRVA = 0x00012520;
				Settings.JmpRVA = 0x00012520;
				Settings.NewCodeRVA = 0x00020000;
				break;
			case 1:
				Settings.FilePath = "Mutation2.vmp.exe";
				Settings.FunctionRVA = 0x0001C8F0;
				Settings.JmpRVA = 0x0001C8F0;
				Settings.NewCodeRVA = 0x0016F000;
				break;
			case 2:
				Settings.FilePath = "Mutation2.x64.vmp.exe";
				Settings.FunctionRVA = 0x0001D680;
				Settings.JmpRVA = 0x0001D680;
				Settings.NewCodeRVA = 0x00177000;
				break;
			case 4:
				Settings.FilePath = @"D:\Code\DNGuardHVM样本\DNGuardUnpackMe v3.8.2.0 Enterprise\有代理方法\4.0\HVMRuntm.wwh.dll";
				Settings.FunctionRVA = 0x2BE0;
				Settings.JmpRVA = 0x2BE0;
				Settings.NewCodeRVA = 0xE9000;
				break;
			default:
				throw new ArgumentOutOfRangeException();
			}
#else
			Console.WriteLine("FilePath:");
			Settings.FilePath = Console.ReadLine().Replace("\"", string.Empty);
			Console.WriteLine("FunctionRVA:");
			Settings.FunctionRVA = uint.Parse(Console.ReadLine().Replace("0x", string.Empty), System.Globalization.NumberStyles.HexNumber);
			Console.WriteLine("JmpRVA:");
			string input = Console.ReadLine();
			if (!string.IsNullOrEmpty(input)) {
				Settings.JmpRVA = uint.Parse(input.Replace("0x", string.Empty), System.Globalization.NumberStyles.HexNumber);
				Console.WriteLine("NewCodeRVA:");
				Settings.NewCodeRVA = uint.Parse(Console.ReadLine().Replace("0x", string.Empty), System.Globalization.NumberStyles.HexNumber);
			}
#endif
			using (IPEImage peHeader = PEImageFactory.Create(Settings.FilePath)) {
				Settings.Bitness = peHeader.Is64Bit ? 64 : 32;
				Settings.ImageBase = peHeader.OptionalHeader.ImageBase;
				if (Settings.JmpRVA != 0) {
					Settings.JmpFOA = (uint)peHeader.ToFOA((RVA)Settings.JmpRVA);
					Settings.NewCodeFOA = (uint)peHeader.ToFOA((RVA)Settings.NewCodeRVA);
				}
			}

			//Program2.MainImpl();
			MainImpl();
		}

		public static void MainImpl() {
			IntPtr p;

			IcedFeatures.Initialize();

			//Test_AnalyzeReadOverlap();
			//Test_AnalyzeWrittenOverlap();
			FileMap.Mmap(Settings.FilePath, true, out p, out _);
			if (Settings.IsForcingImageBase && p != (IntPtr)Settings.ImageBase) {
				Console.WriteLine("请尝试重新运行，使PE文件被映射到默认基址上");
				Console.ReadKey(true);
				return;
			}
			Console.WriteLine();
			List<BasicBlock> basicBlocks = BlockParser.Parse((byte*)p + Settings.FunctionRVA, Settings.Bitness);
			BlockInliner.Inline(basicBlocks);
			MutationDeobfuscator deobfuscator = new MutationDeobfuscator(basicBlocks, Settings.Bitness) {
				InstructionAnalysisHandler = (MutationDeobfuscator sender, InstructionList instructions, int index, bool[] registerMarks, ref RflagsBits rflagsBitMarks) => {
					ref Instruction instruction = ref instructions[index];

					if (instruction.Mnemonic != Mnemonic.Call)
						// 对call特殊处理，因为call没有显式引用ecx等寄存器，但实际上可能会使用到
						return;
					if (Settings.IsVerbose)
						Console.WriteLine("call: " + InstructionToString(instruction));
					switch (sender.Bitness) {
					case 32:
						MarkRegister(Register.ECX);
						MarkRegister(Register.EDX);
						break;
					case 64:
						MarkRegister(Register.RCX);
						MarkRegister(Register.RDX);
						MarkRegister(Register.R8);
						MarkRegister(Register.R9);
						break;
					}

					void MarkRegister(Register register) {
						foreach (Register overlap in sender.AnalyzeReadOverlap(register))
							registerMarks[(int)overlap] = false;
					}
				},
				JunkInstructionHandler = (_, instructions, index) => {
					ref Instruction instruction = ref instructions[index];

					if (instruction.Code == Code.Cmp_r32_rm32 && instruction.Op0Register == Register.ESI && instruction.Op1Register == Register.ESP)
						// cmp esi,esp （VC++栈平衡检测指令）
						return false;
					if (Settings.IsVerbose)
						Console.WriteLine("junk: " + InstructionToString(instruction));
					return true;
				}
			};
			int count = deobfuscator.Deobfuscate();
			BlockSorter.Sort(basicBlocks);
			Console.WriteLine();
			Console.WriteLine($"junk count: {count} (0x{count:X4})");
			Console.WriteLine();
			foreach (BasicBlock basicBlock in basicBlocks) {
				Console.WriteLine("// " + GetBlockIdString(basicBlock) + (basicBlock.IsEmpty ? " (empty)" : string.Empty) + " | count:" + basicBlock.Instructions.Count);
				for (int i = 0; i < basicBlock.Instructions.Count; i++)
					Console.WriteLine($"{IPToString(basicBlock.Instructions[i].IP)} {basicBlock.Instructions[i]}");
				Console.WriteLine();
			}
			FileMap.Dispose(p);
			byte[] code = BlockDeparser.Deparse(basicBlocks, (byte*)p + Settings.NewCodeRVA, Settings.Bitness, false);
			Console.WriteLine($"code size: {code.Length} (0x{code.Length:X4})");
			Console.WriteLine();
			Console.WriteLine("code bin:");
			Console.WriteLine(new string(code.SelectMany(t => t.ToString("X2")).ToArray()));
			Console.WriteLine();
			if (Settings.JmpRVA != 0) {
				byte[] file = File.ReadAllBytes(Settings.FilePath);
				byte[] operandBytes = BitConverter.GetBytes((int)(Settings.NewCodeRVA - (Settings.JmpRVA + 5)));
				file[Settings.JmpFOA] = 0xE9;
				Buffer.BlockCopy(operandBytes, 0, file, (int)Settings.JmpFOA + 1, operandBytes.Length);
				Buffer.BlockCopy(code, 0, file, (int)Settings.NewCodeFOA, code.Length);
				string path = Settings.FilePath.Replace(".exe", ".x.exe").Replace(".dll", ".x.dll");
				File.WriteAllBytes(path, file);
				Console.WriteLine("Saving: " + path);
				Console.WriteLine();
			}
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.Run(new FlowGraphForm {
				BasicBlocks = basicBlocks
			});

			Console.ReadKey(true);
		}

		private static string GetBlockIdString(BasicBlock basicBlock) {
			return "BLK_" + IPToString(basicBlock.IP);
		}

		private static string InstructionToString(in Instruction instruction) {
			return $"{IPToString(instruction.IP)} {instruction}";
		}

		private static string IPToString(ulong ip) {
			return ip.ToString(ip > uint.MaxValue ? "X16" : "X8");
		}

		public static void Test_AnalyzeReadOverlap() {
			MutationDeobfuscator deobfuscator;

			Console.WriteLine("Test_AnalyzeReadOverlap");
			Console.WriteLine();
			Console.WriteLine("16bit:");
			Console.WriteLine();
			deobfuscator = new MutationDeobfuscator(new List<BasicBlock>(), 16);
			for (Register register = Register.AL; register <= Register.BH; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeReadOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			for (Register register = Register.AX; register <= Register.DI; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeReadOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			Console.WriteLine();
			Console.WriteLine();

			Console.WriteLine("32bit:");
			Console.WriteLine();
			deobfuscator = new MutationDeobfuscator(new List<BasicBlock>(), 32);
			for (Register register = Register.AL; register <= Register.BH; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeReadOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			for (Register register = Register.AX; register <= Register.DI; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeReadOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			for (Register register = Register.EAX; register <= Register.EDI; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeReadOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			Console.WriteLine();
			Console.WriteLine();

			Console.WriteLine("64bit:");
			Console.WriteLine();
			deobfuscator = new MutationDeobfuscator(new List<BasicBlock>(), 64);
			for (Register register = Register.AL; register <= Register.R15; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeReadOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			Console.WriteLine();
			Console.WriteLine();
		}

		public static void Test_AnalyzeWrittenOverlap() {
			MutationDeobfuscator deobfuscator;

			Console.WriteLine("Test_AnalyzeWrittenOverlap");
			Console.WriteLine();
			Console.WriteLine("16bit:");
			Console.WriteLine();
			deobfuscator = new MutationDeobfuscator(new List<BasicBlock>(), 16);
			for (Register register = Register.AL; register <= Register.BH; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeWrittenOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			for (Register register = Register.AX; register <= Register.DI; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeWrittenOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			Console.WriteLine();
			Console.WriteLine();

			Console.WriteLine("32bit:");
			Console.WriteLine();
			deobfuscator = new MutationDeobfuscator(new List<BasicBlock>(), 32);
			for (Register register = Register.AL; register <= Register.BH; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeWrittenOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			for (Register register = Register.AX; register <= Register.DI; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeWrittenOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			for (Register register = Register.EAX; register <= Register.EDI; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeWrittenOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			Console.WriteLine();
			Console.WriteLine();

			Console.WriteLine("64bit:");
			Console.WriteLine();
			deobfuscator = new MutationDeobfuscator(new List<BasicBlock>(), 64);
			for (Register register = Register.AL; register <= Register.R15; register++) {
				Console.WriteLine(register);
				foreach (Register overlap in deobfuscator.AnalyzeWrittenOverlap(register))
					Console.WriteLine($"  {overlap}");
			}
			Console.WriteLine();
			Console.WriteLine();
		}
	}
}
