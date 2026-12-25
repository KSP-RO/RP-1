namespace KodeKit
{
    /// <summary>
    /// RP-1's settings for its copy of KodeKit. KodeKit and KodeUI are compiled into RP0.dll from Source/RP0/KodeKit and
    /// Source/RP0/KodeUI, which are plain copies from MechJeb2. Each mod that uses KodeKit writes this class for its own copy.
    /// Two copies in one game must differ in each of these values.
    /// </summary>
    internal static class KodeKitHost
    {
        /// <summary>
        /// The start of KodeKit's own text keys (the "Cancel" of a dialog, a list's "Loading…"), in
        /// GameData/RP-1/Localization/KodeKit-&lt;language&gt;.cfg.
        /// </summary>
        public const string LocPrefix = "#rp0_KodeKit_";

        /// <summary>The tag at the start of every line KodeKit writes to KSP's log.</summary>
        public const string LogTag = "[RP-0 UI]";

        /// <summary>The launch argument that starts the agent bridge, followed by its port ("-arg 8766" or "-arg=8766").</summary>
        public const string AgentArgument = "-rp1-ui-agent";

        /// <summary>The environment variable that starts the agent bridge on its port when the launch argument isn't there.</summary>
        public const string AgentPortVariable = "RP1_UI_AGENT_PORT";

        /// <summary>The environment variable that gives the agent bridge its token, instead of the file it writes.</summary>
        public const string AgentTokenVariable = "RP1_UI_AGENT_TOKEN";

        /// <summary>
        /// Added to the order of every KodeKit overlay (drop-down lists, menus, toasts, dialogs, tooltips). MechJeb uses 0.
        /// Keep the copies at least 20 apart.
        /// </summary>
        public const int OverlayOrderOffset = 20;
    }
}
