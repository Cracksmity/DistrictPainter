using System.Collections.Generic;
using ColossalFramework.Globalization;

namespace DistrictPainter
{
    /// <summary>Simple ES/EN localization table following the active Cities: Skylines language.</summary>
    internal static class Loc
    {
        private static readonly Dictionary<string, string> Es = new Dictionary<string, string>
        {
            { "mod.name", "District Painter" },
            { "mod.desc", "Colorea distritos, parques y edificios en tiempo real con paletas, máscara inteligente y aclarado de fachadas." },
            { "title", "District Painter" },
            { "tip.launcher", "District Painter (Alt+P) — Click izq: abrir/cerrar, Click der + arrastrar: mover" },
            { "tip.close", "Cerrar panel (Esc)" },

            { "tab.zones", "Zonas" },
            { "tab.brush", "Pincel" },

            { "zone.districts", "Distritos" },
            { "zone.parks", "Parques" },
            { "zone.none", "(Sin zonas creadas)" },
            { "zone.pick", "Elegir" },
            { "zone.pick.tip", "Haz click sobre un distrito o parque en el mapa para seleccionarlo" },
            { "zone.pick.active", "Click en mapa..." },
            { "zone.enable", "Activar paleta" },
            { "zone.enabled", "Paleta: ACTIVA" },
            { "zone.disabled", "Paleta: INACTIVA" },
            { "zone.preset", "Preset:" },
            { "zone.colors", "Colores de la paleta (click para editar):" },
            { "zone.addcolor", "+" },
            { "zone.remcolor", "-" },
            { "zone.intensity", "Intensidad" },
            { "zone.shuffle", "Mezclar" },
            { "zone.shuffle.tip", "Cambia la semilla para redistribuir los tonos entre edificios" },
            { "zone.forcemask", "Máscara inteligente" },
            { "zone.forcemask.tip", "Desbloquea el tintado en edificios sin máscara de color respetando ventanas" },
            { "zone.lighten", "Aclarar oscuros" },
            { "zone.lighten.tip", "Desatura y aclara fachadas oscuras para que los tonos claros y pasteles luzcan limpios" },
            { "zone.applysmart", "Aplicar a edificios de la zona" },
            { "zone.clear", "Restaurar zona" },

            { "brush.mode.paint", "Pintar" },
            { "brush.mode.pick", "Gotero" },
            { "brush.mode.erase", "Borrar" },
            { "brush.mode.inspect", "Inspecc." },
            { "brush.tool.on", "Herramienta 3D: ACTIVA" },
            { "brush.tool.off", "Activar herramienta 3D" },
            { "brush.radius", "Radio brocha" },
            { "brush.single", "1 edif." },
            { "brush.usepalette", "Usar paleta aleatoria" },
            { "brush.usesingle", "Usar color único" },
            { "brush.subbuildings", "Incluir sub-edificios" },
            { "brush.color", "Color del pincel:" },
            { "brush.quick", "Tonos rápidos:" },
            { "brush.inspect.empty", "Haz click en un edificio para inspeccionarlo y ajustar su máscara/aclarado." },
            { "brush.inspect.mask_yes", "Máscara nativa: Sí" },
            { "brush.inspect.mask_partial", "Máscara nativa: Parcial" },
            { "brush.inspect.mask_no", "Máscara nativa: No (requiere forzar)" },
            { "brush.inspect.src_override", "Origen: Manual" },
            { "brush.inspect.src_park", "Origen: Parque" },
            { "brush.inspect.src_district", "Origen: Distrito" },
            { "brush.inspect.src_vanilla", "Origen: Original" },
            { "brush.force_building", "Forzar máscara (edificio)" },
            { "brush.force_prefab", "Forzar máscara (todo el modelo)" },
            { "brush.lighten_building", "Aclarar fachada (edificio)" },
            { "brush.lighten_prefab", "Aclarar fachada (todo el modelo)" },
            { "brush.clear_building", "Quitar override" },

            { "hint.paint", "Click izq/arrastrar: pintar | Click der: borrar | [ / ]: radio | Esc: salir" },
            { "hint.pick", "Click izq sobre un edificio para copiar su color | Esc: salir" },
            { "hint.erase", "Click izq/arrastrar: quitar color manual | [ / ]: radio | Esc: salir" },
            { "hint.inspect", "Click izq sobre un edificio para inspeccionar su máscara y fachada | Esc: salir" },
            { "hint.pickzone", "Click izq en cualquier parte del mapa para elegir su distrito o parque | Esc: cancelar" },

            { "status.picked_color", "Color copiado de {0}" },
            { "status.picked_zone", "Seleccionado: {0}" },
            { "status.no_zone_here", "No hay ningún distrito/parque en ese punto" },
            { "status.smart_done", "Máscara aplicada a {0} modelo(s)" },
            { "status.cleared_all", "Todos los colores de la ciudad restaurados" },
            { "status.no_harmony", "Falta Harmony 2 (Workshop 2040656402)" },

            { "opt.group", "District Painter" },
            { "opt.hotkey", "Activar atajo Alt+P para abrir/cerrar panel" },
            { "opt.resetpos", "Restablecer posición del botón y panel" },
            { "opt.clearall", "Borrar todos los colores de la ciudad actual" },
            { "opt.harmony_ok", "Estado de Harmony 2: Conectado correctamente" },
            { "opt.harmony_missing", "Estado de Harmony 2: NO DETECTADO (suscríbete a Harmony 2 en Workshop)" },
            { "hex", "HEX" },
            { "on", "SÍ" },
            { "off", "NO" }
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "mod.name", "District Painter" },
            { "mod.desc", "Recolor districts, park areas, and individual buildings live in-game with palettes, smart masks, and dark-facade lightening." },
            { "title", "District Painter" },
            { "tip.launcher", "District Painter (Alt+P) — Left click: open/close, Right click + drag: move" },
            { "tip.close", "Close panel (Esc)" },

            { "tab.zones", "Zones" },
            { "tab.brush", "Brush" },

            { "zone.districts", "Districts" },
            { "zone.parks", "Parks" },
            { "zone.none", "(No zones created)" },
            { "zone.pick", "Pick" },
            { "zone.pick.tip", "Click on a district or park area on the map to select it" },
            { "zone.pick.active", "Click map..." },
            { "zone.enable", "Enable palette" },
            { "zone.enabled", "Palette: ACTIVE" },
            { "zone.disabled", "Palette: OFF" },
            { "zone.preset", "Preset:" },
            { "zone.colors", "Palette colors (click to edit):" },
            { "zone.addcolor", "+" },
            { "zone.remcolor", "-" },
            { "zone.intensity", "Intensity" },
            { "zone.shuffle", "Shuffle" },
            { "zone.shuffle.tip", "Change seed to redistribute palette shades across buildings" },
            { "zone.forcemask", "Smart mask" },
            { "zone.forcemask.tip", "Unlock tinting on buildings without color masks while preserving windows" },
            { "zone.lighten", "Lighten dark" },
            { "zone.lighten.tip", "Desaturate and lift dark facades so light and pastel tints stay clean" },
            { "zone.applysmart", "Apply to zone buildings" },
            { "zone.clear", "Reset zone" },

            { "brush.mode.paint", "Paint" },
            { "brush.mode.pick", "Picker" },
            { "brush.mode.erase", "Erase" },
            { "brush.mode.inspect", "Inspect" },
            { "brush.tool.on", "3D Tool: ACTIVE" },
            { "brush.tool.off", "Activate 3D tool" },
            { "brush.radius", "Brush radius" },
            { "brush.single", "1 bldg" },
            { "brush.usepalette", "Random from palette" },
            { "brush.usesingle", "Single color" },
            { "brush.subbuildings", "Include sub-buildings" },
            { "brush.color", "Brush color:" },
            { "brush.quick", "Quick swatches:" },
            { "brush.inspect.empty", "Click a building to inspect its color mask and lightening options." },
            { "brush.inspect.mask_yes", "Native mask: Yes" },
            { "brush.inspect.mask_partial", "Native mask: Partial" },
            { "brush.inspect.mask_no", "Native mask: None (force needed)" },
            { "brush.inspect.src_override", "Source: Manual" },
            { "brush.inspect.src_park", "Source: Park Area" },
            { "brush.inspect.src_district", "Source: District" },
            { "brush.inspect.src_vanilla", "Source: Vanilla" },
            { "brush.force_building", "Force mask (building)" },
            { "brush.force_prefab", "Force mask (whole prefab)" },
            { "brush.lighten_building", "Lighten facade (building)" },
            { "brush.lighten_prefab", "Lighten facade (whole prefab)" },
            { "brush.clear_building", "Clear override" },

            { "hint.paint", "Left click/drag: paint | Right click: erase | [ / ]: radius | Esc: exit" },
            { "hint.pick", "Left click a building to sample its color | Esc: exit" },
            { "hint.erase", "Left click/drag: clear manual color | [ / ]: radius | Esc: exit" },
            { "hint.inspect", "Left click a building to inspect its mask and facade | Esc: exit" },
            { "hint.pickzone", "Left click anywhere on the map to pick its district or park | Esc: cancel" },

            { "status.picked_color", "Copied color from {0}" },
            { "status.picked_zone", "Selected: {0}" },
            { "status.no_zone_here", "No district or park area at that point" },
            { "status.smart_done", "Smart mask applied to {0} prefab(s)" },
            { "status.cleared_all", "All city building colors restored" },
            { "status.no_harmony", "Harmony 2 required (Workshop 2040656402)" },

            { "opt.group", "District Painter" },
            { "opt.hotkey", "Enable Alt+P shortcut to toggle panel" },
            { "opt.resetpos", "Reset button and panel positions" },
            { "opt.clearall", "Clear all colors in the current city" },
            { "opt.harmony_ok", "Harmony 2 status: Connected" },
            { "opt.harmony_missing", "Harmony 2 status: NOT FOUND (subscribe to Harmony 2 on Workshop)" },
            { "hex", "HEX" },
            { "on", "ON" },
            { "off", "OFF" }
        };

        private static bool IsSpanish()
        {
            try
            {
                if (LocaleManager.exists)
                {
                    string lang = LocaleManager.instance.language;
                    if (!string.IsNullOrEmpty(lang))
                    {
                        return lang.StartsWith("es");
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static string T(string key)
        {
            Dictionary<string, string> dict = IsSpanish() ? Es : En;
            string val;
            if (dict.TryGetValue(key, out val))
            {
                return val;
            }
            if (En.TryGetValue(key, out val))
            {
                return val;
            }
            return key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(T(key), args);
        }
    }
}
