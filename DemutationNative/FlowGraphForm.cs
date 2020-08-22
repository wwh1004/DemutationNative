using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using ControlFlow.Native.Blocks;
using ControlFlow.Native.Infrastructure;
using Microsoft.Msagl.Drawing;

namespace DemutationNative {
	public partial class FlowGraphForm : Form {
		private string _lastFilePath;
		private IntPtr _p;
		private string _originalTitle;
		public List<BasicBlock> BasicBlocks;

		public FlowGraphForm() {
			InitializeComponent();
			_originalTitle = GetAssemblyAttribute<AssemblyProductAttribute>().Product + " v" + Assembly.GetExecutingAssembly().GetName().Version.ToString() + " by " + GetAssemblyAttribute<AssemblyCopyrightAttribute>().Copyright.Substring(17);
			Text = _originalTitle;
			_tb_FilePath.Text = Settings.FilePath;
			_tb_RVA.Text = "0x" + Settings.FunctionRVA.ToString("X8");
			_tb_FilePath.Enabled = false;
			_tb_RVA.Enabled = false;
		}

		private static T GetAssemblyAttribute<T>() {
			return (T)Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(T), false)[0];
		}

		private unsafe void Btn_Graph_Click(object sender, EventArgs e) {
			try {
				if (_tb_FilePath.Text != _lastFilePath) {
					if (_p != IntPtr.Zero)
						FileMap.Dispose(_p);
					_lastFilePath = _tb_FilePath.Text;
					FileMap.Mmap(_lastFilePath, true, out _p, out _);
				}
			}
			catch {
				MessageBox.Show("无效文件路径", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
				return;
			}
			uint rva;
			try {
				string tokenOrRidText = _tb_RVA.Text.Trim().Replace("0x", string.Empty);
				rva = uint.Parse(tokenOrRidText, NumberStyles.HexNumber);
				Text = _originalTitle + " - 0x" + rva.ToString("0x8");
			}
			catch {
				MessageBox.Show("无效RVA", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
				return;
			}
			try {
				var basicBlocks = BasicBlocks;
				if (!_chk_Demutation.Checked)
					basicBlocks = BlockParser.Parse((byte*)_p + rva, Settings.Bitness);
				GraphMaker maker = new GraphMaker(basicBlocks);
				maker.Make();
				Graph graph = maker.Graph;
				graph.Attr.BackgroundColor = new Color(0xBC, 0xBC, 0xBC);
				_gvw_FlowViwer.Graph = graph;
			}
			catch {
				MessageBox.Show("控制流图绘制失败", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
				return;
			}
		}

		private void FlowGraphForm_DragDrop(object sender, DragEventArgs e) {
			_tb_FilePath.Text = ((string[])e.Data.GetData(DataFormats.FileDrop))[0];
		}

		private void FlowGraphForm_DragEnter(object sender, DragEventArgs e) {
			e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
		}

		protected override void Dispose(bool disposing) {
			if (disposing && (components != null)) {
				components.Dispose();
				FileMap.Dispose(_p);
			}
			base.Dispose(disposing);
		}
	}
}
