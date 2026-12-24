using System.Collections.Generic;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using ClaudeCAD.Plugin.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ClaudeCAD.Plugin.Drawing
{
    /// <summary>
    /// All drawing tool handlers (spec §7). Split into partial files per tool group;
    /// each group has a Register* method called from <see cref="RegisterAll"/>.
    /// </summary>
    public static partial class DrawingService
    {
        public static string PluginVersion => Assembly.GetExecutingAssembly().GetName().Version.ToString();

        /// <summary>Which of the three builds is loaded (PackageContents.xml picks it by AutoCAD release).</summary>
        public static string PluginBuild =>
#if ACAD_R24
            "AutoCAD 2022–2024 (net48)";
#elif ACAD_R26
            "AutoCAD 2027 (net10.0)";
#else
            "AutoCAD 2025–2026 (net8.0)";
#endif

        /// <summary>The .NET runtime AutoCAD actually runs: 2025 / 2026 move from .NET 8 to .NET 10 with their updates.</summary>
        public static string RuntimeName =>
#if ACAD_R24
            ".NET Framework " + System.Environment.Version;
#else
            System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
#endif

        /// <summary>One line for the log, the self-test and the bug report: build, runtime, AutoCAD release.</summary>
        public static string BuildInfo
        {
            get
            {
                string acad = "?";
                try { acad = AcApp.Version + " · " + System.Convert.ToString(AcApp.GetSystemVariable("ACADVER")); } catch { }
                return $"ClaudeCAD {PluginVersion} · bản {PluginBuild} · runtime {RuntimeName} · AutoCAD {acad}";
            }
        }

        public static void RegisterAll(ToolDispatcher d, ITurnHost host)
        {
            RegisterSystem(d, host);
            // phase 1b
            RegisterDraw(d);
            RegisterLayers(d);
            RegisterBatchAndInfo(d);
            // phase 1c
            RegisterQuery(d);
            RegisterModify(d);
            // phase 1d
            RegisterAnnotation(d);
            RegisterBlocks(d);
            RegisterStyles(d);
            RegisterView(d, host);
            // phase 2
            RegisterLayouts(d, host);
            RegisterXrefs(d);
            RegisterTrimExtend(d);
            // v0.6: Claude looks at the drawing
            RegisterCapture(d);
            // self-check before a turn reports done (docs/ke-hoach-tu-kiem.md)
            RegisterVerify(d, host);
            RegisterSnap(d);
            // 2D tools upgrade (docs/ke-hoach-nang-cap-tool-2d.md)
            RegisterEdit(d);
            RegisterWallGrid(d);
            RegisterAnnotateImport(d);
            // "Bản vẽ gốc" G3: gắn nền, đọc trong nền (BaseDrawingTools.cs)
            RegisterBaseDrawing(d);
            // bản vẽ shop (docs/ke-hoach-ve-shop.md): khung tên, bảng danh mục, khối lượng, xuất Excel
            RegisterShop(d);
            RegisterShopDetail(d);
        }

        private static void RegisterSystem(ToolDispatcher d, ITurnHost host)
        {
            // v0.9.14: answered by ChatController.HandleToolCall off the main thread (it waits for the network); here
            // only so the name is known (catalogue, "Available tools") and refused inside batch_execute / macros
            d.Register(new ToolDef("check_updates", false, (ctx, p) =>
                throw ToolException.Invalid("check_updates do khung chat trả lời, không dùng trong batch_execute hay macro."), noDocument: true));

            // "Thư mục làm việc": answered by ChatController.HandleFolderToolAsync off the main thread; here only so the names
            // are known and refused inside batch_execute / macros
            foreach (var name in FolderTools.Names)
                d.Register(new ToolDef(name, false, (ctx, p) =>
                    throw ToolException.Invalid(p.Tool + " do khung chat trả lời, không dùng trong batch_execute hay macro."), noDocument: true));

            // Phase 1a: two-way IPC check. Read-only, no document required.
            d.Register(new ToolDef("ping", false, (ctx, p) =>
            {
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                return new Dictionary<string, object>
                {
                    ["pong"] = true,
                    ["echo"] = p.Get("message"),
                    ["plugin_version"] = PluginVersion,
                    ["plugin_build"] = PluginBuild,
                    ["runtime"] = RuntimeName,
                    ["acad_version"] = AcApp.Version.ToString(),
                    ["drawing"] = doc != null ? System.IO.Path.GetFileName(doc.Name) : null,
                };
            }, noDocument: true));
        }
    }
}
