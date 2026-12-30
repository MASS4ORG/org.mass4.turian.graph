namespace Turian.Editor.Graph;

/// <summary>The captioned fields that property panels of graph documents share.</summary>
public static class GraphFields
{
    /// <summary>A line of text in the panel's text color.</summary>
    public static void Label(Gui gui, string text)
    {
        ArgumentNullException.ThrowIfNull(gui);
        gui.DrawText(text, ThemeTokens.Current.Text(12), ThemeTokens.Current.Ink, centerInRect: false);
    }

    /// <summary>A number field.</summary>
    /// <returns>The new number, or null while it is unchanged.</returns>
    public static double? Number(Gui gui, string id, string caption, double value, double step, bool nonNegative)
    {
        Label(gui, caption);
        var edited = value;
        var changed = nonNegative
            ? gui.NumberField(ref edited, step, 0, format: "0.###", id: id).Changed
            : gui.NumberField(ref edited, step, format: "0.###", id: id).Changed;
        return changed ? edited : null;
    }

    /// <summary>A checkbox.</summary>
    /// <returns>The new value, or null while it is unchanged.</returns>
    public static bool? Flag(Gui gui, string id, string caption, bool value)
    {
        Label(gui, caption);
        return gui.Checkbox(ref value, id: id).Changed ? value : null;
    }

    /// <summary>A dropdown over the values of an enum.</summary>
    /// <returns>The picked value, or null while it is unchanged.</returns>
    public static T? Choice<T>(Gui gui, string id, string caption, T current) where T : struct, Enum
    {
        Label(gui, caption);
        var values = Enum.GetValues<T>();
        var index = Array.IndexOf(values, current);
        return gui.Dropdown([.. values.Select(static value => (Content)value.ToString())], ref index, id: id).Changed
            ? values[index]
            : null;
    }

    /// <summary>A dropdown over the graph's variables of the accepted types.</summary>
    /// <param name="gui">The interface.</param>
    /// <param name="document">The graph whose variables are offered.</param>
    /// <param name="id">The field's identity.</param>
    /// <param name="caption">What the variable is for.</param>
    /// <param name="current">The variable picked now; empty for none.</param>
    /// <param name="accepts">Whether a variable of a type may be picked.</param>
    /// <param name="allowNone">Whether the field offers to pick no variable, which gives an empty id.</param>
    /// <returns>The picked variable, or null while it is unchanged.</returns>
    public static Guid? Variable(Gui gui, GraphDocument document, string id, string caption, Guid current,
        Func<StableId, bool> accepts, bool allowNone)
    {
        ArgumentNullException.ThrowIfNull(document);
        Label(gui, caption);
        var options = document.Variables.Where(variable => accepts(variable.TypeId))
            .OrderBy(static variable => variable.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var offset = allowNone ? 1 : 0;
        var index = Array.FindIndex(options, option => option.Id.Value == current) + offset;
        List<Content> items = allowNone ? [(Content)"None"] : [];
        items.AddRange(options.Select(static option => (Content)option.Name));
        var placeholder = current == Guid.Empty ? "Pick a variable" : GraphVariableEdits.NameOf(document, current);
        if (!gui.Dropdown([.. items], ref index, placeholder, id: id).Changed)
        {
            return null;
        }
        return index < offset ? Guid.Empty : options[index - offset].Id.Value;
    }
}
