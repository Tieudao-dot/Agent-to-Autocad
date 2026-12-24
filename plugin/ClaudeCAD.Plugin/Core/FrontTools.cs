using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeCAD.Plugin.Core
{
    /// <summary>
    /// Lệnh nào chạy được khi bản vẽ của nó đang nằm sau bản vẽ khác (docs/spec-lam-viec-song-song.md, đợt 2). Danh sách "chạy nền được" là danh
    /// sách cho phép: lệnh không có tên ở đây thì chờ người dùng quay lại, nên quên khai báo chỉ làm chậm chứ không vẽ nhầm file.
    /// </summary>
    public static class FrontTools
    {
        /// <summary>Chỉ đụng tới database của đúng bản vẽ, không qua màn hình, biến hệ thống hay LayoutManager.</summary>
        public static readonly string[] Background =
        {
            "get_drawing_info", "list_entities", "count_entities", "get_entity", "find_text", "measure_distance", "measure_area", "get_bounding_box", "get_snap_points",
            "list_layers", "list_block_defs", "get_block_attributes", "get_dynamic_props", "list_styles", "list_xrefs", "list_base_entities", "verify_drawing", "batch_execute",
            "draw_line", "draw_polyline", "draw_circle", "draw_arc", "draw_ellipse", "draw_spline", "draw_rectangle", "draw_polygon", "draw_point", "draw_xline", "draw_ray",
            "draw_hatch", "draw_wipeout", "draw_revcloud", "draw_wall", "draw_grid",
            "add_text", "add_mtext", "add_dim_linear", "add_dim_aligned", "add_dim_angular", "add_dim_radial", "add_dim_diameter", "add_dim_ordinate", "add_dim_continue",
            "add_dim_baseline", "add_mleader", "add_table", "add_annotation_extra",
            "define_block", "insert_block", "set_block_attributes", "set_dynamic_props", "reset_dynamic_block",
            "move_entities", "copy_entities", "rotate_entities", "scale_entities", "mirror_entities", "offset_entity", "array_rect", "array_polar", "fillet_entities",
            "chamfer_entities", "explode_entities", "join_entities", "erase_entities", "set_entity_props", "edit_text", "edit_polyline", "trim_entities", "extend_entities",
            "edit_geometry", "match_properties", "set_draw_order", "overkill_entities", "divide_curve", "combine_entities",
            "create_layer", "set_current_layer", "set_layer_props", "create_text_style", "set_current_styles", "purge_unused",
        };

        /// <summary>Cần màn hình, biến hệ thống, trang in hay dòng lệnh của bản vẽ đứng trước.</summary>
        public static readonly string[] Front =
        {
            "capture_view", "zoom_extents", "zoom_window", "regen", "save_drawing", "undo_last_turn", "plot_pdf", "list_plot_media", "list_layouts", "create_layout",
            "set_current_layout", "delete_layout", "add_viewport", "set_viewport", "create_dim_style", "import_file", "attach_xref", "reload_xref", "detach_xref", "bind_xref",
            "attach_base_drawing",
        };

        /// <summary>Không đụng bản vẽ nào.</summary>
        public static readonly string[] NoDrawing = { "ping", "check_updates", "set_chat_standard" };

        private static readonly HashSet<string> Free = new HashSet<string>(Background.Concat(NoDrawing), StringComparer.Ordinal);

        public static bool Needs(string tool, IDictionary<string, object> p)
        {
            if (tool == null || !Free.Contains(tool)) return true;
            object v = null;
            if (tool == "draw_hatch") return p != null && p.TryGetValue("inside_points", out v) && v != null;   // dò vùng kín theo màn hình
            if (tool != "batch_execute" || p == null || !p.TryGetValue("calls", out v) || !(v is List<object> calls)) return false;
            return calls.OfType<Dictionary<string, object>>().Any(c => Needs(c.TryGetValue("tool", out var t) ? t as string : null, c.TryGetValue("params", out var cp) ? cp as Dictionary<string, object> : null));
        }
    }

    /// <summary>Chỗ chạy của các file: tối đa <see cref="Max"/> file có lượt đang chạy, file tới sau xếp hàng theo thứ tự chờ.</summary>
    public static class FileSlots
    {
        public const int Max = 3;

        /// <param name="running">số file khác đang chạy.</param>
        /// <param name="others">các file khác đang muốn chạy, chờ từ lúc nào.</param>
        /// <param name="since">file này chờ từ lúc nào (chưa chờ: lúc này).</param>
        public static bool CanStart(int running, IEnumerable<DateTime> others, DateTime since, int max = Max) => running + others.Count(o => o < since) < max;
    }
}
