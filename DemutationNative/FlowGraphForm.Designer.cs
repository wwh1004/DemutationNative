namespace DemutationNative {
	partial class FlowGraphForm {
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		#region Windows Form Designer generated code

		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent() {
            Microsoft.Msagl.Core.Geometry.Curves.PlaneTransformation planeTransformation1 = new Microsoft.Msagl.Core.Geometry.Curves.PlaneTransformation();
            this.panel1 = new System.Windows.Forms.Panel();
            this._chk_Demutation = new System.Windows.Forms.CheckBox();
            this._tb_RVA = new System.Windows.Forms.TextBox();
            this._tb_FilePath = new System.Windows.Forms.TextBox();
            this._btn_Graph = new System.Windows.Forms.Button();
            this._gvw_FlowViwer = new Microsoft.Msagl.GraphViewerGdi.GViewer();
            this.panel1.SuspendLayout();
            this.SuspendLayout();
            // 
            // panel1
            // 
            this.panel1.Controls.Add(this._chk_Demutation);
            this.panel1.Controls.Add(this._tb_RVA);
            this.panel1.Controls.Add(this._tb_FilePath);
            this.panel1.Controls.Add(this._btn_Graph);
            this.panel1.Dock = System.Windows.Forms.DockStyle.Top;
            this.panel1.Location = new System.Drawing.Point(0, 0);
            this.panel1.Margin = new System.Windows.Forms.Padding(3, 4, 3, 4);
            this.panel1.Name = "panel1";
            this.panel1.Size = new System.Drawing.Size(998, 49);
            this.panel1.TabIndex = 0;
            // 
            // _chk_Demutation
            // 
            this._chk_Demutation.AutoSize = true;
            this._chk_Demutation.Checked = true;
            this._chk_Demutation.CheckState = System.Windows.Forms.CheckState.Checked;
            this._chk_Demutation.Location = new System.Drawing.Point(760, 16);
            this._chk_Demutation.Name = "_chk_Demutation";
            this._chk_Demutation.Size = new System.Drawing.Size(94, 21);
            this._chk_Demutation.TabIndex = 4;
            this._chk_Demutation.Text = "Demutation";
            this._chk_Demutation.UseVisualStyleBackColor = true;
            // 
            // _tb_RVA
            // 
            this._tb_RVA.Location = new System.Drawing.Point(566, 14);
            this._tb_RVA.Name = "_tb_RVA";
            this._tb_RVA.Size = new System.Drawing.Size(184, 23);
            this._tb_RVA.TabIndex = 2;
            // 
            // _tb_FilePath
            // 
            this._tb_FilePath.Location = new System.Drawing.Point(12, 14);
            this._tb_FilePath.Name = "_tb_FilePath";
            this._tb_FilePath.Size = new System.Drawing.Size(548, 23);
            this._tb_FilePath.TabIndex = 1;
            // 
            // _btn_Graph
            // 
            this._btn_Graph.Location = new System.Drawing.Point(867, 11);
            this._btn_Graph.Name = "_btn_Graph";
            this._btn_Graph.Size = new System.Drawing.Size(119, 29);
            this._btn_Graph.TabIndex = 0;
            this._btn_Graph.Text = "Graph";
            this._btn_Graph.UseVisualStyleBackColor = true;
            this._btn_Graph.Click += new System.EventHandler(this.Btn_Graph_Click);
            // 
            // _gvw_FlowViwer
            // 
            this._gvw_FlowViwer.ArrowheadLength = 10D;
            this._gvw_FlowViwer.AsyncLayout = false;
            this._gvw_FlowViwer.AutoScroll = true;
            this._gvw_FlowViwer.BackwardEnabled = false;
            this._gvw_FlowViwer.BuildHitTree = true;
            this._gvw_FlowViwer.CurrentLayoutMethod = Microsoft.Msagl.GraphViewerGdi.LayoutMethod.UseSettingsOfTheGraph;
            this._gvw_FlowViwer.Dock = System.Windows.Forms.DockStyle.Fill;
            this._gvw_FlowViwer.EdgeInsertButtonVisible = true;
            this._gvw_FlowViwer.FileName = "";
            this._gvw_FlowViwer.ForwardEnabled = false;
            this._gvw_FlowViwer.Graph = null;
            this._gvw_FlowViwer.InsertingEdge = false;
            this._gvw_FlowViwer.LayoutAlgorithmSettingsButtonVisible = true;
            this._gvw_FlowViwer.LayoutEditingEnabled = true;
            this._gvw_FlowViwer.Location = new System.Drawing.Point(0, 49);
            this._gvw_FlowViwer.LooseOffsetForRouting = 0.25D;
            this._gvw_FlowViwer.MouseHitDistance = 0.05D;
            this._gvw_FlowViwer.Name = "_gvw_FlowViwer";
            this._gvw_FlowViwer.NavigationVisible = true;
            this._gvw_FlowViwer.NeedToCalculateLayout = true;
            this._gvw_FlowViwer.OffsetForRelaxingInRouting = 0.6D;
            this._gvw_FlowViwer.PaddingForEdgeRouting = 8D;
            this._gvw_FlowViwer.PanButtonPressed = false;
            this._gvw_FlowViwer.SaveAsImageEnabled = true;
            this._gvw_FlowViwer.SaveAsMsaglEnabled = true;
            this._gvw_FlowViwer.SaveButtonVisible = true;
            this._gvw_FlowViwer.SaveGraphButtonVisible = true;
            this._gvw_FlowViwer.SaveInVectorFormatEnabled = true;
            this._gvw_FlowViwer.Size = new System.Drawing.Size(998, 506);
            this._gvw_FlowViwer.TabIndex = 0;
            this._gvw_FlowViwer.TightOffsetForRouting = 0.125D;
            this._gvw_FlowViwer.ToolBarIsVisible = true;
            this._gvw_FlowViwer.Transform = planeTransformation1;
            this._gvw_FlowViwer.UndoRedoButtonsVisible = true;
            this._gvw_FlowViwer.WindowZoomButtonPressed = false;
            this._gvw_FlowViwer.ZoomF = 1D;
            this._gvw_FlowViwer.ZoomWindowThreshold = 0.05D;
            // 
            // FlowGraphForm
            // 
            this.AllowDrop = true;
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(998, 555);
            this.Controls.Add(this._gvw_FlowViwer);
            this.Controls.Add(this.panel1);
            this.Font = new System.Drawing.Font("微软雅黑", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.Margin = new System.Windows.Forms.Padding(3, 4, 3, 4);
            this.Name = "FlowGraphForm";
            this.Text = "FlowGraph";
            this.WindowState = System.Windows.Forms.FormWindowState.Maximized;
            this.DragDrop += new System.Windows.Forms.DragEventHandler(this.FlowGraphForm_DragDrop);
            this.DragEnter += new System.Windows.Forms.DragEventHandler(this.FlowGraphForm_DragEnter);
            this.panel1.ResumeLayout(false);
            this.panel1.PerformLayout();
            this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Panel panel1;
		private System.Windows.Forms.Button _btn_Graph;
		private Microsoft.Msagl.GraphViewerGdi.GViewer _gvw_FlowViwer;
		private System.Windows.Forms.TextBox _tb_FilePath;
		private System.Windows.Forms.TextBox _tb_RVA;
		private System.Windows.Forms.CheckBox _chk_Demutation;
	}
}
