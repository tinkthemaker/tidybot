using UnityEngine;
using Verse;

namespace AutocleanerBot;

[StaticConstructorOnStartup]
public sealed class Gizmo_BotStatus : Gizmo
{
    private const int WindowId = 84719201;

    private static readonly Texture2D FullBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.22f, 0.70f, 0.67f));
    private static readonly Texture2D LowBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.85f, 0.45f, 0.16f));
    private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.12f, 0.14f, 0.15f));

    public required PawnAutocleanerBot Bot { get; init; }

    public override float Order { get; set; } = -100f;

    public override float GetWidth(float maxWidth) => 148f;

    public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
    {
        Rect overRect = new(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
        Find.WindowStack.ImmediateWindow(WindowId, overRect, WindowLayer.GameUI, delegate
        {
            Rect inner = overRect.AtZero().ContractedBy(6f);
            Rect labelRect = new(inner.x, inner.y, inner.width, 28f);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.Label(labelRect, "AB_BatteryHeader".Translate(Bot.StatusLabel));

            Rect barRect = new(inner.x, inner.yMax - 30f, inner.width, 28f);
            float max = Mathf.Max(1f, Bot.MaxCharge);
            float fill = Mathf.Clamp01(Bot.Charge / max);
            Widgets.FillableBar(barRect, fill, Bot.LowPower ? LowBarTex : FullBarTex, EmptyBarTex, doBorder: true);

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(barRect, $"{Bot.Charge:F0} / {max:F0}");
            Text.Anchor = TextAnchor.UpperLeft;
        });

        return new GizmoResult(GizmoState.Clear);
    }
}
