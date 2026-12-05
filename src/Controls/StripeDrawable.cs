using ClapSlate.Services;

namespace ClapSlate.Controls;

/// <summary>Draws a clapper stick: rounded bar with diagonal stripes.</summary>
public sealed class StripeDrawable : IDrawable
{
    public StripeStyle Style { get; set; } = StripeStyle.Classic;

    /// <summary>Stripe slant direction; the top and bottom sticks lean opposite ways, like a real slate.</summary>
    public bool LeanRight { get; set; } = true;

    /// <summary>Draw the hinge pin at the left end.</summary>
    public bool ShowHinge { get; set; }

    static readonly Color[] Classic = [Colors.White, Color.FromArgb("#111111")];
    static readonly Color[] ColorBars =
    [
        Color.FromArgb("#F2F2F2"), Color.FromArgb("#F2E600"), Color.FromArgb("#00E1F2"), Color.FromArgb("#00E600"),
        Color.FromArgb("#F200E6"), Color.FromArgb("#F20000"), Color.FromArgb("#0010F2"),
    ];
    static readonly Color[] RedWhite = [Colors.White, Color.FromArgb("#D7141A")];
    static readonly Color[] YellowBlack = [Color.FromArgb("#FFD400"), Color.FromArgb("#111111")];

    public void Draw(ICanvas canvas, RectF r)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        var palette = Style switch
        {
            StripeStyle.ColorBars => ColorBars,
            StripeStyle.RedWhite => RedWhite,
            StripeStyle.YellowBlack => YellowBlack,
            _ => Classic,
        };

        float radius = Math.Min(8, r.Height * 0.18f);
        canvas.SaveState();
        var clip = new PathF();
        clip.AppendRoundedRectangle(r, radius);
        canvas.ClipPath(clip);

        canvas.FillColor = Color.FromArgb("#111111");
        canvas.FillRectangle(r);

        float h = r.Height;
        float stripeW = Math.Max(h * 0.9f, 18);
        float slant = h * 0.75f * (LeanRight ? 1 : -1);
        int i = 0;
        for (float x = r.Left - Math.Abs(slant) - stripeW; x < r.Right + Math.Abs(slant) + stripeW; x += stripeW, i++)
        {
            canvas.FillColor = palette[i % palette.Length];
            var p = new PathF();
            p.MoveTo(x + slant, r.Top);
            p.LineTo(x + slant + stripeW, r.Top);
            p.LineTo(x + stripeW, r.Bottom);
            p.LineTo(x, r.Bottom);
            p.Close();
            canvas.FillPath(p);
        }
        canvas.RestoreState();

        canvas.StrokeColor = Color.FromArgb("#2A2A2A");
        canvas.StrokeSize = 1.5f;
        canvas.DrawRoundedRectangle(r, radius);

        if (ShowHinge)
        {
            float d = h * 0.42f;
            float cx = r.Left + h * 0.5f, cy = r.Top + h * 0.5f;
            canvas.FillColor = Color.FromArgb("#9A9A9A");
            canvas.FillCircle(cx, cy, d / 2);
            canvas.FillColor = Color.FromArgb("#444444");
            canvas.FillCircle(cx, cy, d / 5);
        }
    }
}
