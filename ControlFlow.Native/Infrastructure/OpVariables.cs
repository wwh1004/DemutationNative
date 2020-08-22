using System.Collections.Generic;
using Iced.Intel;

namespace ControlFlow.Native.Infrastructure {
	/// <summary>
	/// 变量类型
	/// </summary>
	public enum OpVariableType {
		/// <summary>
		/// 寄存器
		/// </summary>
		Register,

		/// <summary>
		/// 标志位
		/// </summary>
		RflagsBit,

		/// <summary>
		/// 使用寄存器加偏移的间接寻址
		/// </summary>
		RegisterIndirect,

		/// <summary>
		/// 直接使用地址的间接寻址
		/// </summary>
		AddressIndirect
	}

	/// <summary>
	/// 表示一个变量
	/// </summary>
	public interface IOpVariable {
		/// <summary>
		/// 名称
		/// </summary>
		string Name { get; }

		/// <summary>
		/// 类型
		/// </summary>
		OpVariableType Type { get; }
	}

	/// <summary>
	/// 寄存器变量
	/// </summary>
	public sealed class RegisterOpVariable : IOpVariable {
		private static readonly Dictionary<Register, RegisterOpVariable> _opVariables;
		private readonly Register _register;

		/// <summary />
		public static IEnumerable<RegisterOpVariable> OpVariables => _opVariables.Values;

		/// <summary />
		public Register Register => _register;

		/// <summary />
		public string Name => _register.ToString();

		/// <summary />
		public OpVariableType Type => OpVariableType.Register;

		static RegisterOpVariable() {
			_opVariables = new Dictionary<Register, RegisterOpVariable>();
			for (Register register = Register.AL; register <= Register.R15; register++)
				_opVariables[register] = new RegisterOpVariable(register);
			for (Register register = Register.XMM0; register <= Register.ZMM31; register++)
				_opVariables[register] = new RegisterOpVariable(register);
		}

		private RegisterOpVariable(Register register) {
			_register = register;
		}

		/// <summary>
		/// 是否有对应的 <see cref="RegisterOpVariable"/> 实例
		/// </summary>
		/// <param name="register"></param>
		/// <returns></returns>
		public static bool HasOpVariable(Register register) {
			return (Register.AL <= register && register <= Register.R15) || (Register.XMM0 <= register && register <= Register.ZMM31);
		}

		/// <summary>
		/// 获取变量
		/// </summary>
		/// <param name="register"></param>
		/// <returns></returns>
		public static RegisterOpVariable GetOpVariable(Register register) {
			return _opVariables[register];
		}
	}

	/// <summary>
	/// 标志位变量
	/// </summary>
	public sealed class RflagsBitOpVariable : IOpVariable {
		private static readonly Dictionary<RflagsBits, RflagsBitOpVariable> _opVariables;
		private readonly RflagsBits _rflagsBit;

		/// <summary />
		public static IEnumerable<RflagsBitOpVariable> OpVariables => _opVariables.Values;

		/// <summary />
		public RflagsBits RflagsBit => _rflagsBit;

		/// <summary />
		public string Name => _rflagsBit.ToString();

		/// <summary />
		public OpVariableType Type => OpVariableType.RflagsBit;

		static RflagsBitOpVariable() {
			_opVariables = new Dictionary<RflagsBits, RflagsBitOpVariable>();
			for (int i = 0; i < 9; i++) {
				RflagsBits rflagsBit;

				rflagsBit = (RflagsBits)(1 << i);
				_opVariables[rflagsBit] = new RflagsBitOpVariable(rflagsBit);
			}
		}

		private RflagsBitOpVariable(RflagsBits rflagsBit) {
			_rflagsBit = rflagsBit;
		}

		/// <summary>
		/// 获取变量
		/// </summary>
		/// <param name="rflagsBit"></param>
		/// <returns></returns>
		public static RflagsBitOpVariable GetOpVariable(RflagsBits rflagsBit) {
			return _opVariables[rflagsBit];
		}
	}

	///// <summary>
	///// 寄存器加偏移间接寻址的变量
	///// </summary>
	//public sealed class RegisterIndirectOpVar : IOpVariable {
	//	/// <summary>
	//	/// 是否是栈上的变量
	//	/// </summary>
	//	public bool IsStackVariable => throw new NotImplementedException();

	//	/// <summary />
	//	public string Name => throw new NotImplementedException();

	//	/// <summary />
	//	public OpVariableType Type => OpVariableType.RegisterIndirect;

	//	/// <summary>
	//	/// 获取变量
	//	/// </summary>
	//	/// <param name="register"></param>
	//	/// <param name="variableOffset"></param>
	//	/// <returns></returns>
	//	public static RegisterIndirectOpVar GetOpVariable(Register register, uint variableOffset) {
	//		throw new NotImplementedException();
	//	}

	//	/// <summary>
	//	/// 获取变量
	//	/// </summary>
	//	/// <param name="register"></param>
	//	/// <param name="fixup"></param>
	//	/// <param name="variableOffset"></param>
	//	/// <returns></returns>
	//	public static RegisterIndirectOpVar GetOpVariable(Register register, uint fixup, uint variableOffset) {
	//		Debug.Assert(register == Register.ESP || register == Register.EBP || register == Register.RSP || register == Register.RBP);
	//		throw new NotImplementedException();
	//	}
	//}
}
