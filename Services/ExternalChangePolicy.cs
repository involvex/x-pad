namespace x_pad.Services;

/// <summary>Decision for an open buffer whose on-disk timestamp is newer than the last load/save.</summary>
public enum ExternalChangeAction
{
    /// <summary>Disk text matches the buffer; only stamp LastWriteTimeUtc.</summary>
    IgnoreIdentical,

    /// <summary>Reload from disk without prompting.</summary>
    Reload,

    /// <summary>Show Reload / Keep Mine.</summary>
    Prompt
}

/// <summary>Pure rules for VS Code-style auto-reload of externally changed files.</summary>
public static class ExternalChangePolicy
{
    /// <summary>
    /// Chooses whether to reload silently, prompt, or only update the timestamp.
    /// Call only after confirming the on-disk timestamp is newer than the tab's stamp.
    /// </summary>
    public static ExternalChangeAction Decide(
        bool autoReloadEnabled,
        bool isDirty,
        bool textIdentical)
    {
        if (textIdentical)
            return ExternalChangeAction.IgnoreIdentical;

        if (autoReloadEnabled && !isDirty)
            return ExternalChangeAction.Reload;

        return ExternalChangeAction.Prompt;
    }
}
