namespace Descent;

internal record struct Point2(decimal X, decimal Y);
internal record struct Step(int Cycle, Point2 Position, decimal Value, decimal Residual);

internal record Quadratic(decimal A, decimal B, decimal C, decimal D, decimal E, decimal F)
{
    public decimal Determinant => 4*A*B - C*C;
    public bool IsConvex => A > 0 && Determinant > 0;
    public Point2 Minimum => new((C*E-2*B*D)/Determinant, (C*D-2*A*E)/Determinant);

    public decimal Value(Point2 p) =>
        p.X*(A*p.X+C*p.Y+D) + p.Y*(B*p.Y+E) + F;

    public List<Step> Solve(Point2 start, decimal tolerance, int limit)
    {
        if (!IsConvex || tolerance <= 0 || limit < 1)
            throw new ArgumentException("Проверьте функцию и параметры спуска.");
        List<Step> steps = [];
        var (x,y) = start;
        for (int k = 0; ; k++)
        {
            var p = new Point2(x,y);
            decimal residual = Math.Max(Math.Abs(2*A*x+C*y+D), Math.Abs(2*B*y+C*x+E));
            steps.Add(new(k, p, Value(p), residual));
            if (residual <= tolerance || k == limit) return steps;

            // Минимизируем вдоль X, затем вдоль Y с обновлённым X.
            x = -(C*y+D)/(2*A);
            y = -(C*x+E)/(2*B);
        }
    }
}
