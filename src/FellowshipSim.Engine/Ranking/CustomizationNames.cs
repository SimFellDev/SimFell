using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Engine.Ranking;

public static class CustomizationNames
{
    public const string TimesSign = "×";

    public static string Of(string hero, CustomizationCount customization) =>
        customization.Kind == CustomizationKind.Gems && GemItem.Find(customization.Id) is { } gem
            ? gem.Name
            : ModifierNames.Of(hero, new Modifier(CustomizationKinds.ModifierKindOf(customization.Kind) ?? ModifierKind.Aspect, customization.Id));

    public static string CountedOf(string hero, CustomizationCount customization) => Counted(Of(hero, customization), customization.Count);

    public static string Counted(string name, int count) => Math.Abs(count) == 1 ? name : $"{Math.Abs(count)} {TimesSign} {name}";
}
