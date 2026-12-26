using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel.Food;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel.Food;

namespace LumiFeast.Game.UI;

/// <summary>What the player owns in the food run: the bag, energy, friends, eaten dishes, ingredients. Also the cards at the pot.</summary>
public partial class FoodHud : Control
{
    public const string DishKeys = "food.dish.";
    public const string MonsterKeys = "food.monster.";
    public const string RuleKeys = "food.rule.";
    private const string LineKeys = "food.line.";
    private const float Left = 48;
    private const float Top = 96;
    private const float Slot = 92;
    private const float Small = 56;
    private const float Gap = 14;
    private const float PipWidth = 120;
    private const float PipHeight = 22;
    private const float CardWidth = 330;
    private const float CardHeight = 290;
    private const float CardTop = 190;
    private const float CardGap = 30;
    private const float ChosenRise = 18;
    private const float LineTop = 170;
    private const int FlashTicks = 24;

    private static readonly Color Back = new(0.1f, 0.06f, 0.12f, 0.75f);
    private static readonly Color Full = new("ffcf4a");
    private static readonly Color Filling = new("c98a3c");
    private static readonly Color Failed = new("ff5a4a");
    private static readonly Color Dim = new(1, 1, 1, 0.4f);
    private static readonly Color Paper = new("fffdf4");
    private static readonly Color PaperDim = new("d9d2c4");
    private static readonly Color Ink = new("4a2c20");
    private static readonly Color Chosen = new("ff9a3c");

    private FoodRun? _run;
    private int _failed;

    public FoodHud()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <param name="run">Null: nothing to show.</param>
    public void Show(FoodRun? run)
    {
        _run = run is { WithFood: true } ? run : null;
        QueueRedraw();
    }

    /// <summary>C without a full pip.</summary>
    public void ShowNoEnergy() => _failed = FlashTicks;

    public override void _PhysicsProcess(double delta)
    {
        _failed = Mathf.Max(0, _failed - 1);
        if (_run is not null)
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_run is not { IsOver: false } run)
        {
            return;
        }

        if (run.Scene is not null)
        {
            DrawScene(run);
            return;
        }

        DrawBag(run);
        DrawEnergy(run);
        DrawFriends(run);
        DrawRow(run.Kitchen.Ingredients, new Vector2(UiCommon.ScreenWidth - Left, 40), Small, true);
        if (run.Phase == FoodPhase.Pot)
        {
            DrawCards(run);
        }
    }

    private static string Text(string key) => GameServices.Messages.Get(key);

    private void Write(string text, Vector2 at, int size, Color color, float width = -1, bool outlined = true)
    {
        var align = width > 0 ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        if (outlined)
        {
            DrawMultilineStringOutline(ThemeDB.FallbackFont, at, text, align, width, size, -1, Mathf.RoundToInt(size * 0.3f), Colors.Black);
        }

        DrawMultilineString(ThemeDB.FallbackFont, at, text, align, width, size, -1, color);
    }

    private void DrawBag(FoodRun run)
    {
        var at = new Rect2(Left, Top, Slot, Slot);
        DrawRect(at, Back);
        Write(Text(MessageKeys.FoodBag), at.Position + new Vector2(0, Slot + 28), 24, Colors.White, Slot);
        if (run.Kitchen.Bag is { } dish)
        {
            DrawTextureRect(FoodPictures.Get(dish.Id), at.Grow(-8), false);
            Write(GameServices.Messages.Get(MessageKeys.FoodBagRule, Text(run.Eaten.Contains(dish) ? MessageKeys.FoodEatenBefore : RuleKeys + dish.Id)), at.Position + new Vector2(Slot + Gap, Slot + 28), 24, Colors.White);
        }
    }

    private void DrawEnergy(FoodRun run)
    {
        var useful = run.Friends.Count > 0;
        for (var i = 0; i < run.Def.Energy.MaxPips; i++)
        {
            var at = new Rect2(Left + Slot + Gap + (i * (PipWidth + 8)), Top, PipWidth, PipHeight);
            DrawRect(at.Grow(3), _failed / 4 % 2 == 1 ? Failed : Back);
            var share = i < run.Energy.Pips ? 1 : i == run.Energy.Pips ? run.Energy.NextShare : 0;
            var color = share >= 1 ? Full : Filling;
            DrawRect(new Rect2(at.Position, new Vector2(at.Size.X * share, at.Size.Y)), useful ? color : color with { A = 0.45f });
        }
    }

    /// <summary>The front friend is big and carries the C when it can come.</summary>
    private void DrawFriends(FoodRun run)
    {
        var at = new Vector2(Left + Slot + Gap, Top + PipHeight + Gap);
        for (var i = 0; i < run.Friends.Count; i++)
        {
            var friend = run.Friends[i];
            var ready = i == 0 && friend.IsReady && run.Energy.Pips > 0;
            var texture = GameServices.Texture($"{friend.Monster.View.Folder}/{friend.Monster.View.Healed}");
            var height = i == 0 ? Small + 6 : Small * 0.75f;
            DrawTextureRect(texture, new Rect2(at + new Vector2(0, Small + 6 - height), new Vector2(texture.GetWidth() * height / texture.GetHeight(), height)), false, ready ? Colors.White : new Color(1, 1, 1, 0.65f));
            at.X += Small + Gap;
            if (ready)
            {
                Write("C", at + new Vector2(-6, Small - 8), 34, Full);
                at.X += 28;
            }
        }

        DrawRow([.. run.Eaten.Select(dish => dish.Id)], new Vector2(Left + Slot + Gap + (2 * (PipWidth + 8)) + Gap, Top - 6), Small, false);
    }

    private void DrawRow(IReadOnlyList<string> ids, Vector2 at, float size, bool fromRight)
    {
        for (var i = 0; i < ids.Count; i++)
        {
            var x = fromRight ? at.X - ((ids.Count - i) * (size + 6)) : at.X + (i * (size + 6));
            DrawTextureRect(FoodPictures.Get(ids[i]), new Rect2(x, at.Y, size, size), false);
        }
    }

    private void DrawCards(FoodRun run)
    {
        var options = run.Kitchen.Options;
        var left = (UiCommon.ScreenWidth - (options.Count * CardWidth) - ((options.Count - 1) * CardGap)) / 2;
        for (var i = 0; i < options.Count; i++)
        {
            var dish = options[i];
            var chosen = dish == run.Choice;
            var card = new Rect2(left + (i * (CardWidth + CardGap)), CardTop - (chosen ? ChosenRise : 0), CardWidth, CardHeight);
            DrawStyleBox(UiCommon.RoundPanel(chosen ? Chosen : Back, 0), card.Grow(chosen ? 9 : 4));
            DrawStyleBox(UiCommon.RoundPanel(chosen ? Paper : PaperDim, 0), card);
            DrawTextureRect(FoodPictures.Get(dish.Id), new Rect2(card.Position + new Vector2((CardWidth - 130) / 2, 8), new Vector2(130, 130)), false, chosen ? Colors.White : Dim with { A = 0.8f });
            Write(Text(DishKeys + dish.Id), card.Position + new Vector2(8, 178), 32, Ink, CardWidth - 16, false);
            Write(run.Eaten.Contains(dish) ? Text(MessageKeys.FoodEatenBefore) : Text(RuleKeys + dish.Id), card.Position + new Vector2(10, 218), 26, Ink, CardWidth - 20, false);
        }

        var keys = Text(run.Kitchen.Bag is null ? MessageKeys.FoodPotKeys : MessageKeys.FoodPotKeysFull);
        Write(options.Count > 1 ? $"{Text(MessageKeys.FoodPotChoose)}    {keys}" : keys, new Vector2(0, CardTop + CardHeight + 62), 34, Colors.White, UiCommon.ScreenWidth);
    }

    private void DrawScene(FoodRun run)
    {
        var scene = run.Scene!;
        if (scene.HasLine && run.Phase == FoodPhase.Feeding)
        {
            var alpha = Mathf.Min(1, Mathf.Min(scene.Share, 1 - scene.Share) * 8);
            Write(Text(LineKeys + scene.Step), new Vector2(0, LineTop), 46, new Color(1, 1, 1, alpha), UiCommon.ScreenWidth, alpha > 0.9f);
        }

        if (run.Phase == FoodPhase.Feeding)
        {
            Write(Text(MessageKeys.FoodSkip), new Vector2(UiCommon.ScreenWidth - 330, 72), 24, scene.SkipShare > 0 ? Full : PaperDim);
        }
    }
}
