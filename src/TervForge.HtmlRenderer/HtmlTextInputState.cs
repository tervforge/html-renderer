using System.Linq;
using System.Runtime.CompilerServices;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;

namespace TervForge.HtmlRenderer;

/// <summary>A snapshot of editable text values for in-memory document history.</summary>
public sealed class HtmlTextInputState
{
    private static readonly ConditionalWeakTable<IDocument, HashSet<IHtmlInputElement>> EditedInputs = new();
    private readonly Dictionary<(FieldKey Key, int Occurrence), SavedValue> _values;

    private readonly record struct FieldKey(
        string Id, string Name, string Type, string? FormId, string? FormName, string? FormAction, string? FormMethod);
    private readonly record struct SavedValue(string? DefaultValue, string Value);

    private HtmlTextInputState(Dictionary<(FieldKey, int), SavedValue> values) => _values = values;

    internal static void SetEditedValue(IHtmlInputElement input, string value)
    {
        input.Value = value;
        if (input.Owner is { } document)
            EditedInputs.GetValue(document, static _ => new HashSet<IHtmlInputElement>(ReferenceEqualityComparer.Instance)).Add(input);
    }

    internal static HtmlTextInputState? Capture(IDocument document)
    {
        if (!EditedInputs.TryGetValue(document, out var edited))
            return null;

        var values = new Dictionary<(FieldKey, int), SavedValue>();
        foreach (var (input, key) in EnumerateFields(document))
        {
            if (edited.Contains(input) && CanRestore(input))
                values.Add(key, new SavedValue(input.GetAttribute("value"), input.Value ?? ""));
        }

        return values.Count == 0 ? null : new HtmlTextInputState(values);
    }

    /// <summary>Restores matching controls in a new DOM before rendering it.</summary>
    public void Restore(IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        foreach (var (input, key) in EnumerateFields(document))
        {
            if (_values.TryGetValue(key, out var saved) &&
                input.GetAttribute("value") == saved.DefaultValue && CanRestore(input))
                SetEditedValue(input, saved.Value);
        }
    }

    private static IEnumerable<(IHtmlInputElement Input, (FieldKey, int) Key)> EnumerateFields(IDocument document)
    {
        var occurrences = new Dictionary<FieldKey, int>();
        foreach (var input in document.GetElementsByTagName("input").OfType<IHtmlInputElement>())
        {
            if (input.Type is not ("text" or "search") ||
                (string.IsNullOrEmpty(input.Id) && string.IsNullOrEmpty(input.Name)))
                continue;

            var form = input.Form;
            var key = new FieldKey(input.Id, input.Name, input.Type, form?.Id,
                form?.Name, form?.GetAttribute("action"), form?.Method);
            var index = occurrences.GetValueOrDefault(key);
            occurrences[key] = index + 1;
            yield return (input, (key, index));
        }
    }

    private static bool CanRestore(IHtmlInputElement input)
    {
        if (input.IsDisabled() || input.IsReadOnly)
            return false;

        var setting = input.GetAttribute("autocomplete")?.Trim();
        if (string.IsNullOrEmpty(setting))
            setting = input.Form?.GetAttribute("autocomplete")?.Trim();

        return setting is null || !setting.ToLowerInvariant().Split(
            [' ', '\t', '\r', '\n', '\f'], StringSplitOptions.RemoveEmptyEntries).Any(token =>
            token is "off" or "one-time-code" or "current-password" or "new-password" ||
            token.StartsWith("cc-", StringComparison.Ordinal));
    }
}
