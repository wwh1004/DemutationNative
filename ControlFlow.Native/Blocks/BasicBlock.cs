using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Iced.Intel;

namespace ControlFlow.Native.Blocks {
	/// <summary>
	/// 分支类型
	/// </summary>
	public enum BranchType {
		/// <summary>
		/// 无条件跳转
		/// </summary>
		Unconditional,

		/// <summary>
		/// 跳转到未知位置
		/// </summary>
		Indirect,

		/// <summary>
		/// 条件跳转
		/// </summary>
		Conditional
	}

	/// <summary>
	/// 基本块
	/// </summary>
	[DebuggerDisplay("{ToDebugString()}")]
	public sealed class BasicBlock {
		private readonly InstructionList _instructions;
		private readonly ulong _ip;
		private BranchType _branchType;
		private BasicBlock _fallThrough;
		private BasicBlock _conditionalTarget;
		private List<BasicBlock> _switchTargets;
		private Stack<object> _extraDataStack;

		/// <summary>
		/// 指令
		/// </summary>
		public InstructionList Instructions => _instructions;

		/// <summary>
		/// 是否为一个空的块（不包括跳转指令）
		/// </summary>
		public bool IsEmpty => _instructions.Count == 1;

		/// <summary>
		/// 基本块起始IP
		/// </summary>
		public ulong IP => _ip;

		/// <summary>
		/// 分支指令
		/// </summary>
		public ref Instruction BranchInstruction => ref _instructions[_instructions.Count - 1];

		/// <summary>
		/// 分支类型
		/// </summary>
		public BranchType BranchType {
			get => _branchType;
			set => _branchType = value;
		}

		/// <summary>
		/// 是否有 <see cref="FallThrough"/>
		/// </summary>
		public bool HasFallThrough => _branchType != BranchType.Indirect;

		/// <summary>
		/// 是否有 <see cref="ConditionalTarget"/>
		/// </summary>
		public bool HasConditionalTarget => _branchType == BranchType.Conditional;

		/// <summary>
		/// 是否可能有 <see cref="SwitchTargets"/>
		/// </summary>
		public bool MayHaveSwitchTargets => _branchType == BranchType.Indirect;

		/// <summary>
		/// 直达块（跳转目标已知）
		/// </summary>
		public BasicBlock FallThrough {
			get => _fallThrough;
			set => _fallThrough = value;
		}

		/// <summary>
		/// 当条件成立时跳转到的块（跳转目标已知）
		/// </summary>
		public BasicBlock ConditionalTarget {
			get => _conditionalTarget;
			set => _conditionalTarget = value;
		}

		/// <summary>
		/// Switch指令跳转块
		/// </summary>
		public List<BasicBlock> SwitchTargets {
			get => _switchTargets;
			set => _switchTargets = value;
		}

		/// <summary>
		/// 是否有额外数据
		/// </summary>
		public bool HasExtraData => !(_extraDataStack is null) && _extraDataStack.Count != 0;

		/// <summary>
		/// 构造器
		/// </summary>
		public BasicBlock() : this(0) {
		}

		/// <summary>
		/// 构造器
		/// </summary>
		/// <param name="ip"></param>
		public BasicBlock(ulong ip) {
			_instructions = new InstructionList();
			_ip = ip;
		}

		/// <summary>
		/// 添加一个额外数据
		/// </summary>
		/// <param name="obj"></param>
		public void PushExtraData(object obj) {
			if (_extraDataStack is null)
				_extraDataStack = new Stack<object>();
			_extraDataStack.Push(obj);
		}

		/// <summary>
		/// 删除一个额外数据
		/// </summary>
		public void PopExtraData() {
			_extraDataStack.Pop();
		}

		/// <summary>
		/// 获取最后一个额外数据，但不删除
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <returns></returns>
		public T PeekExtraData<T>() {
			return (T)_extraDataStack.Peek();
		}

		private string ToDebugString() {
			StringBuilder sb;

			sb = new StringBuilder();
			sb.Append("ip:");
			sb.Append("0x" + _ip.ToString(_ip > uint.MaxValue ? "X16" : "X8"));
			sb.Append(" ");
			if (IsEmpty) {
				sb.Append("empty");
				sb.Append(" ");
			}
			sb.Append("br:");
			sb.Append(BranchInstruction.ToString());
			return sb.ToString();
		}
	}
}
