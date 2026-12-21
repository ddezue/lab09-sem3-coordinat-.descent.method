using System.Globalization;

namespace Descent;

internal sealed class MainForm : Form
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        Application.Run(new MainForm());
    }

    private static readonly Color Ink = Color.FromArgb(32,44,60);
    private readonly string[] names = ["a · x²","b · y²","c · xy","d · x","e · y","f","x₀","y₀","Точность ε","Лимит циклов"];
    private readonly TextBox[] fields = new TextBox[10];
    private readonly Label result = CreateLabel("",Ink,true,11);
    private readonly Label status = CreateLabel("",Color.DimGray);
    private readonly DataGridView grid = CreateGrid();
    private readonly Plot plot = new() { Dock = DockStyle.Fill };
    private List<Step> steps = [];

    public MainForm()
    {
        Text = "Метод покоординатного спуска";
        Font = new Font("Segoe UI",9.5f);
        BackColor = Color.FromArgb(244,247,251);
        ForeColor = Ink;
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(990,710);
        ClientSize = new Size(1160,738);
        StartPosition = FormStartPosition.CenterScreen;
        var menu = new MenuStrip();
        menu.Items.Add("Рассчитать",null,(_,_)=>Calculate());
        menu.Items.Add("Пример",null,(_,_)=>Sample());
        menu.Items.Add("Очистить",null,(_,_)=>Array.ForEach(fields,t=>t.Clear()));
        MainMenuStrip = menu;
        var root = new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(15), ColumnCount=2, RowCount=1 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,410));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var left = Stack(420,0);
        var right = Stack(0,215);
        root.Controls.Add(left,0,0);
        root.Controls.Add(right,1,0);
        Controls.Add(root);
        Controls.Add(menu);

        var input = new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=6,RowCount=9 };
        for(int i=0;i<6;i++) input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,1));
        for(int i=0;i<9;i++) input.RowStyles.Add(new RowStyle(SizeType.Percent,1));
        void Add(Control control,int col,int row,int span)
        {
            input.Controls.Add(control,col,row);
            input.SetColumnSpan(control,span);
        }
        Add(CreateLabel("F(x, y) = ax² + by² + cxy + dx + ey + f",Ink,true,12),0,0,6);
        Add(CreateLabel("Коэффициенты функции",Ink,true),0,1,6);
        Add(CreateLabel("Начальная точка",Ink,true),0,5,6);
        for(int i=0;i<fields.Length;i++)
        {
            int row = i<6 ? 2+i/2 : 6+(i-6)/2;
            int col = i%2*3;
            int width = i<8 ? 1 : 2;
            Add(CreateLabel(names[i],Ink),col,row,width);
            var box = fields[i] = new TextBox { Anchor=AnchorStyles.Left|AnchorStyles.Right, AccessibleName=names[i] };
            box.TextChanged += (_,_)=>ResetResults();
            Add(box,col+width,row,3-width);
        }
        var run = CreateButton("Рассчитать",(_,_)=>Calculate());
        AcceptButton = run;
        Add(run,0,8,2);
        Add(CreateButton("Пример",(_,_)=>Sample()),2,8,2);
        Add(CreateButton("Очистить",(_,_)=>Array.ForEach(fields,t=>t.Clear())),4,8,2);
        Group(left,0,"Исходные данные",input);
        var output = Stack(0,72);
        output.Controls.Add(result,0,0);
        output.Controls.Add(status,0,1);
        Group(left,1,"Результат",output);
        Group(right,0,"Линии уровня и траектория спуска",plot);
        Group(right,1,"Итерации   •   один цикл проходит по X и Y",grid);
        grid.ReadOnly = true;
        grid.VirtualMode = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        foreach(var name in new[]{"Цикл","X","Y","F(x, y)","‖∇f‖∞"})
            grid.Columns.Add(CreateColumn(name,name=="Цикл"?50:100));
        grid.CellValueNeeded += (_,e)=>{
            if(e.RowIndex>=steps.Count) return;
            var (k,p,v,r) = steps[e.RowIndex];
            e.Value = e.ColumnIndex switch {0=>k,1=>Fmt(p.X),2=>Fmt(p.Y),3=>Fmt(v),_=>Fmt(r)};
        };
        Sample();
    }

    static TableLayoutPanel Stack(int top,int bottom)
    {
        var panel = new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=2 };
        foreach(int h in new[]{top,bottom})
            panel.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
        return panel;
    }

    static void Group(TableLayoutPanel parent,int row,string title,Control child)
    {
        var group = CreateGroup(title,new Padding(4));
        group.Controls.Add(child);
        parent.Controls.Add(group,0,row);
    }

    void Sample()
    {
        string[] values = ["2","2","-3","2","-5","0","-4","6","0,000001","500"];
        for(int i=0;i<values.Length;i++) fields[i].Text=values[i];
        Calculate();
    }

    void ResetResults()
    {
        grid.RowCount=0;
        steps=[];
        plot.ShowSteps(steps);
        result.Text="";
        status.ForeColor=Color.DimGray;
        status.Text="Введите данные и нажмите «Рассчитать».";
        foreach(var field in fields) field.BackColor=Color.White;
    }

    void Fail(int index,string message)
    {
        status.ForeColor=Color.Firebrick;
        status.Text=message;
        fields[index].BackColor=Color.MistyRose;
        fields[index].Focus();
        fields[index].SelectAll();
    }

    static string Fmt(decimal value) => value.ToString("G12");

    void Calculate()
    {
        ResetResults();
        var v = new decimal[10];
        for(int i=0;i<v.Length;i++)
        {
            string s = fields[i].Text.Trim().Replace(',','.');
            if(s.Length>28 || !decimal.TryParse(s,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,out v[i]) || v[i] is < -10000 or > 10000)
            {
                Fail(i,$"Поле «{names[i]}» требует число от −10 000 до 10 000. Используйте запятую или точку.");
                return;
            }
            if(i<6 && decimal.Round(v[i],5)!=v[i])
            {
                Fail(i,"Для коэффициентов допустимо до пяти знаков после запятой.");
                return;
            }
        }
        if(v[8] is < 0.000000000001m or > 1)
        {
            Fail(8,"Точность должна быть от 0,000000000001 до 1.");
            return;
        }
        if(v[9]<1 || decimal.Truncate(v[9])!=v[9])
        {
            Fail(9,"Лимит циклов должен быть целым числом от 1 до 10 000.");
            return;
        }
        var q = new Quadratic(v[0],v[1],v[2],v[3],v[4],v[5]);
        if(!q.IsConvex)
        {
            Fail(0,"Нужна строго выпуклая функция. Требуется a > 0, b > 0 и 4ab > c².");
            return;
        }
        try { steps=q.Solve(new(v[6],v[7]),v[8],(int)v[9]); }
        catch(OverflowException)
        {
            Fail(0,"Числа слишком велики при вычислении. Измените коэффициенты или начальную точку.");
            return;
        }
        var (k,p,value,r)=steps[^1];
        bool ok=r<=v[8];
        result.Text=$"X = {Fmt(p.X)}      Y = {Fmt(p.Y)}\nf = {Fmt(value)}     Циклов — {k}";
        status.ForeColor=ok?Color.DarkGreen:Color.Firebrick;
        status.Text=(ok?"Минимум найден.":"Достигнут лимит. Показано последнее приближение.")+$"\n‖∇f‖∞ = {Fmt(r)}";
        grid.RowCount=steps.Count;
        plot.ShowSteps(steps,q);
    }
    private static GroupBox CreateGroup(string title, Padding margin) => new()
    {
        Text = title, Dock = DockStyle.Fill, Margin = margin,
        Padding = new Padding(10, 9, 10, 9)
    };

    private static Label CreateLabel(string text, Color color, bool bold = false, float fontSize = 9.5f) => new()
    {
        Text = text, Dock = DockStyle.Fill, Margin = Padding.Empty,
        ForeColor = color, Font = new Font("Segoe UI", fontSize, bold ? FontStyle.Bold : FontStyle.Regular),
        TextAlign = ContentAlignment.MiddleLeft, UseCompatibleTextRendering = true
    };

    private static Button CreateButton(string text, EventHandler onClick)
    {
        var button = new Button { Text = text, AutoSize = true };
        button.Click += onClick;
        return button;
    }

    private static DataGridView CreateGrid() => new()
    {
        Dock = DockStyle.Fill, Margin = Padding.Empty,
        BackgroundColor = Color.White, BorderStyle = BorderStyle.FixedSingle,
        GridColor = Color.FromArgb(217, 225, 234), RowHeadersVisible = false,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false, EnableHeadersVisualStyles = false,
        ColumnHeadersHeight = 28, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        RowTemplate = { Height = 25 },
        ColumnHeadersDefaultCellStyle =
        {
            BackColor = Color.FromArgb(226, 236, 248), ForeColor = Ink,
            SelectionBackColor = Color.FromArgb(226, 236, 248), SelectionForeColor = Ink
        },
        DefaultCellStyle =
        {
            BackColor = Color.White, ForeColor = Ink,
            SelectionBackColor = Color.FromArgb(199, 223, 247), SelectionForeColor = Ink
        }
    };

    private static DataGridViewTextBoxColumn CreateColumn(string title, float weight) => new()
    {
        HeaderText = title, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
        FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable
    };
}

