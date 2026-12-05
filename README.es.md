# District Painter (Cities: Skylines 1)

[English](README.md) | **Español**

Mod para **Cities: Skylines 1** que permite colorear **distritos, áreas de parque/campus y edificios individuales** en tiempo real dentro del juego sin abrir el Editor de Assets.

- **Versión:** `1.0.0`
- **Requisito:** [Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) (Steam Workshop ID `2040656402`)
- **Idiomas:** Español e Inglés (detectado automáticamente según el idioma del juego)
- **Seguro para partidas:** Guarda todas las paletas, overrides y reglas dentro del propio `.crp`. Si desactivas el mod, la partida sigue cargando sin errores.

---

## Características

- **Paletas por Distrito y Parque/Campus:** asigna de 1 a 6 colores personalizados (deslizadores RGB + código HEX) a cualquier distrito o área de parque (Parklife / Campus / Industrias), con 12 presets incluidos (*Mediterráneo*, *Nórdico Costero*, *Pueblo Colonial*, *Ladrillo Histórico*, *Jardín y Salvia*, *Puerto y Brisa*, *Jaipur Terracota*, *Crema & Dorado*, *Sakura Pastel*, *Corazón Rosa*, *Lavanda & Rosa*, *Fucsia & Magenta*), control de intensidad y semilla aleatoria determinista.
- **Pincel 3D, Cuentagotas e Inspector:** pinta un edificio o arrastra con brocha de radio ajustable (`1 edif.`, `20 m`, `45 m`, `80 m`, `120 m`), copia tonos con el cuentagotas, borra overrides, inspecciona la cobertura de máscara nativa y propaga automáticamente a sub-edificios.
- **Máscara inteligente (`_ACIMap`):** desbloquea el tintado en monumentos, edificios únicos y assets del Workshop sin mapa de color, respetando ventanas reflectantes (`_XYSMap`) e iluminación nocturna, con soporte para vistas aéreas (LOD).
- **Aclarar fachadas oscuras (`_MainTex`):** desatura y aclara fachadas oscuras en memoria (sin tocar archivos del juego en disco) para que los tonos claros y pasteles luzcan limpios en lugar de marrones.

---

## Controles dentro del juego

| Control | Acción |
|---|---|
| **Botón flotante (paleta)** o `Alt + P` | Abrir / cerrar el panel (atajo configurable en Opciones) |
| **Clic derecho + arrastrar** sobre el botón | Mover su posición (guardada en `DistrictPainter.xml`) |
| **Clic izquierdo / arrastrar** (Pincel 3D) | Pintar, muestrear, borrar o inspeccionar según el modo activo |
| **Clic derecho** (Pincel 3D) | Borrar color manual del edificio señalado |
| `[` / `]` (o `-` / `+`) | Reducir / aumentar radio de brocha |
| `Esc` | Salir de la herramienta 3D o cancelar selección de zona |

---

## Requisitos

- **[Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402)** (Steam Workshop ID `2040656402`) activado en **Gestor de contenido → Mods**.

---

## Instalación

### Desde Releases
1. Suscríbete y activa **Harmony 2** (`2040656402`).
2. Descarga el paquete de GitHub Releases (`DistrictPainter.dll` y `CitiesHarmony.API.dll`).
3. Copia ambos archivos en:
   ```text
   %LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\DistrictPainter\
   ```
4. Abre Cities: Skylines y activa **District Painter** en **Gestor de contenido → Mods**.

### Compilar desde el código fuente (Windows)
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Compila `bin\DistrictPainter.dll` e instala tanto `DistrictPainter.dll` como `CitiesHarmony.API.dll` en `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\DistrictPainter\`.

Opciones:
- `-NoInstall` — solo compila `bin\DistrictPainter.dll` sin instalar.
- `-GameDir "C:\Ruta\A\Cities_Skylines"` — indica una ruta personalizada del juego.
- `-HarmonyDll "..."` / `-HarmonyApiDll "..."` — indica rutas personalizadas a `CitiesHarmony.Harmony.dll` o `CitiesHarmony.API.dll` (también se autodetectan en `.\lib\`, Mods locales o Steam Workshop).

Si ocurre algún problema, busca `[DistrictPainter]` en `Cities_Data\output_log.txt`.

## Licencia

MIT — ver [LICENSE](LICENSE).
