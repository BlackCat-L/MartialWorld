using System.Collections.Generic;
using UnityEditor;
using GladeAgenticAI.Core.Tools;

namespace GladeAgenticAI.Core.Tools.Implementations.Editor
{
    public class ManageEditorTool : ITool
    {
        public string Name => "manage_editor";

        public string Execute(Dictionary<string, object> args)
        {
            string action = args.ContainsKey("action") ? args["action"]?.ToString() : "";

            if (string.IsNullOrEmpty(action))
                return ToolUtils.CreateErrorResponse("action is required (play, pause, stop, get_state)");

            switch (action.ToLower())
            {
                case "play":
                    EditorApplication.isPlaying = true;
                    return ToolUtils.CreateSuccessResponse("Play Mode started", new Dictionary<string, object>
                    {
                        { "isPlaying", true },
                        { "action", "play" }
                    });

                case "pause":
                    EditorApplication.isPaused = !EditorApplication.isPaused;
                    return ToolUtils.CreateSuccessResponse(
                        EditorApplication.isPaused ? "Play Mode paused" : "Play Mode resumed",
                        new Dictionary<string, object>
                        {
                            { "isPaused", EditorApplication.isPaused },
                            { "isPlaying", EditorApplication.isPlaying },
                            { "action", "pause" }
                        });

                case "stop":
                    EditorApplication.isPlaying = false;
                    return ToolUtils.CreateSuccessResponse("Play Mode stopped", new Dictionary<string, object>
                    {
                        { "isPlaying", false },
                        { "action", "stop" }
                    });

                case "get_state":
                    return ToolUtils.CreateSuccessResponse("Editor state retrieved", new Dictionary<string, object>
                    {
                        { "isPlaying", EditorApplication.isPlaying },
                        { "isPaused", EditorApplication.isPaused },
                        { "isCompiling", EditorApplication.isCompiling },
                        { "isUpdating", EditorApplication.isUpdating }
                    });

                default:
                    return ToolUtils.CreateErrorResponse($"Unknown action: {action}. Supported: play, pause, stop, get_state");
            }
        }
    }
}
