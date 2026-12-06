<div align="center">

# 🎵 MiVisualizador

**Visualizador de música y widgets para el escritorio de Windows 11**

Escucha lo que suena en tu PC y lo convierte en efectos animados que viven en tu fondo de pantalla, junto con widgets de música, letras, reloj, calendario y estadísticas del sistema.

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)
![WPF](https://img.shields.io/badge/UI-WPF-0078D4?logo=windows)
![Windows 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?logo=windows11)
![C#](https://img.shields.io/badge/C%23-12-239120?logo=csharp)
[![Versión](https://img.shields.io/github/v/release/matiblast/MiVisualizador?label=versi%C3%B3n)](https://github.com/matiblast/MiVisualizador/releases/latest)

**[🌐 Sitio web](https://matiblast.github.io/MiVisualizador/) · [⬇️ Descargar](https://github.com/matiblast/MiVisualizador/releases/latest)**

![Escritorio con MiVisualizador](docs/img/panel-desktop.png)

</div>

---

## ✨ Qué hace

- **Captura el audio del sistema** (WASAPI loopback con NAudio): funciona con Spotify, YouTube, juegos o cualquier cosa que suene. No necesita micrófono y **no graba nada ni lo envía a ningún sitio**.
- **Dibuja efectos en el escritorio**: detrás de tus ventanas y encima del fondo de pantalla.
- **Widgets independientes**: cada uno en su propia ventana, que puedes arrastrar, redimensionar, ordenar y apagar.
- **Pantalla completa** (`Ctrl+Alt+F`) con portada, visualizador y controles de reproducción.
- **Lee la canción actual** desde los controles multimedia de Windows (título, artista, portada, reproducir/pausar/saltar).
- **Letras sincronizadas** descargadas de [LRCLIB](https://lrclib.net) (API pública y gratuita).
- **Perfiles** para guardar y cambiar entre distintas combinaciones de widgets.
- **Ahorro de energía**: baja a 20 fps en silencio y se pausa si un juego o una ventana maximizada tapa la pantalla.

## 🖼️ Capturas

| Panel de widgets | Pantalla completa |
|---|---|
| ![Widgets](docs/img/panel-widgets.png) | ![Pantalla completa](docs/img/panel-fullscreen.png) |

| Audio | Sistema |
|---|---|
| ![Audio](docs/img/panel-audio.png) | ![Sistema](docs/img/panel-system.png) |

## 🌈 Efectos

Cada efecto tiene varios modos y se colorea con la paleta que elijas (o con los colores de la portada de la canción).

| | | |
|---|---|---|
| ![Barras](docs/img/fx-bars_0.png)<br>**Barras**: Clásico, Espejo, Bloques, Línea | ![Orb](docs/img/fx-orb_0.png)<br>**Orb**: Esfera, Anillo, Portada, Alambre | ![Orb alambre](docs/img/fx-orb_3.png)<br>**Orb · Alambre** |
| ![Vinyl](docs/img/fx-vinyl_0.png)<br>**Vinyl**: Tocadiscos, Solo disco, Vinilo de color, Con base | ![Waterfall](docs/img/fx-waterfall_0.png)<br>**Waterfall**: Cae, Sube, Espejo | ![Terrain](docs/img/fx-terrain_0.png)<br>**Terrain**: Malla, Sólido, Atardecer |
| ![Starfield](docs/img/fx-starfield_0.png)<br>**Starfield**: Viaje, Puntos, Espiral | ![Meters](docs/img/fx-meters_0.png)<br>**Meters**: agujas VU de equipo de audio | ![Fluid](docs/img/fx-fluid_2.png)<br>**Fluid**: Humo, Tinta, Espejo |

**Otros efectos:** Scope (Línea, Espejo, Circular), Particles (Explosión, Fuente, Lluvia), Hex pulse (Rejilla, Contorno, Ondas), Glitch box, Constelaciones (Red, Galaxia), Casete, CD (Rueda de canción, Con título, Solo disco) y Neón.

**Efectos de pantalla:** Entornos (Automático, que lee cada canción y elige el mundo, o uno fijo: Calma, Soñador, Melancólico, Groove, Ruta, Enérgico, Intenso), Brillo de pantalla (Bordes, Abajo, Esquinas, Barras en el borde) y Fondo de portada (Difuminada, Nítida, Respira).

**Paletas:** Portada, Aurora, Nebulosa, Atardecer, Océano, Bosque y Blanco.

## 🧩 Widgets

| Widget | Descripción |
|---|---|
| Now playing | Reproductor con portada, barra de progreso y controles |
| Texto de la canción | Título y artista sobre el fondo |
| Letra | Letra sincronizada que se desplaza con la canción |
| Reloj | Reloj digital con fecha |
| Calendario | Mes actual con la semana desde el lunes |
| Monitor del sistema | CPU, GPU (uso y temperatura), RAM y red |
| Espacio en disco | Uso de cada unidad |
| Estadísticas de escucha | Lo que más escuchaste |

## ⌨️ Atajos

| Atajo | Acción |
|---|---|
| `Ctrl+Alt+M` | Ocultar o mostrar los widgets |
| `Ctrl+Alt+F` | Pantalla completa |
| Clic en el icono de la bandeja | Abrir el panel |

En pantalla completa: `Espacio` reproducir/pausar · `←` `→` canción anterior/siguiente · `A` cambiar modo · `V` siguiente visualizador · `C` siguiente color · `Esc` salir.

## 🚀 Instalar y ejecutar

### Descargar (recomendado)

1. Descarga **[MiVisualizador-1.1.0-win-x64.zip](https://github.com/matiblast/MiVisualizador/releases/latest)** de la última versión.
2. Descomprímelo donde quieras.
3. Haz doble clic en **`Abrir MiVisualizador.vbs`**. Aparece un icono junto al reloj: haz clic en él para abrir el panel.

Necesita Windows 10 (build 19041) u 11 y el [.NET Desktop Runtime 8](https://dotnet.microsoft.com/download/dotnet/8.0). Si no lo tienes, la app te abre la página de descarga.

### Desde el código

Necesita el [SDK de .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone https://github.com/matiblast/MiVisualizador.git
cd MiVisualizador
dotnet build MiVisualizador/MiVisualizador.csproj -c Release -o _build
dotnet _build/MiVisualizador.dll
```

O haz doble clic en **`Ejecutar.cmd`**: compila la primera vez y lanza la app sin ventana de consola. `MiVisualizador.vbs` hace lo mismo, sin parpadeo, y sirve para crear un acceso directo.

> **Smart App Control:** si Windows bloquea `MiVisualizador.exe` por no estar firmado, lánzalo con `dotnet MiVisualizador.dll` (es lo que hace `Ejecutar.cmd`), porque `dotnet.exe` sí está firmado.

Si la app ya está abierta, volver a lanzarla abre el panel.

## 🏗️ Estructura del proyecto

```
MiVisualizador/
├── App.xaml(.cs)          Arranque, instancia única y modos de prueba
├── AudioCapture.cs        Captura WASAPI loopback (NAudio)
├── SpectrumAnalyzer.cs    FFT → bandas de frecuencia, bajos y volumen
├── MediaInfoService.cs    Canción actual desde los controles multimedia de Windows
├── DesktopHost.cs         Coloca las ventanas en el escritorio (Progman/WorkerW)
├── AppSettings.cs         Ajustes y perfiles
├── TrayIcon.cs            Icono y menú de la bandeja
├── Engine/                Motor: una ventana por widget, pantalla completa, efectos de pantalla
├── Effects/               Los efectos de audio, paletas y utilidades de dibujo
├── Widgets/               Now playing, letras, reloj, calendario, sistema, disco, estadísticas
└── Ui/                    El panel de control (Widgets, Audio, Pantalla completa, Perfiles, Sistema)
```

### Cómo funciona

1. `AudioCapture` recibe el audio que suena en el PC y `SpectrumAnalyzer` lo convierte en un espectro suavizado.
2. `VisualEngine` reparte en cada fotograma el espectro y la canción actual a todos los widgets activos.
3. Cada widget vive en una `WidgetWindow` transparente, situada justo encima del fondo del escritorio y detrás de las demás ventanas.
4. Los efectos se dibujan con `DrawingContext` de WPF; las paletas pueden tomar los colores de la portada.

## 🧪 Modos de prueba

Sirven para revisar la interfaz y los efectos sin tocar el escritorio:

| Argumento | Qué hace |
|---|---|
| `--panelshots <carpeta>` | Guarda cada página del panel en PNG |
| `--fxshots <carpeta> id1,id2 ancho alto` | Dibuja cada modo de esos efectos en PNG |
| `--snapshots <carpeta>` | Dibuja todos los efectos en PNG |
| `--trywidgets salida.png` | Abre los widgets unos segundos, captura la pantalla y sale |

Ejemplo:

```powershell
dotnet _build/MiVisualizador.dll --fxshots capturas orb,vinyl 640 360
```

## 📝 Notas

- En Windows 11 24H2 o posterior, las ventanas hijas de `Progman` no se dibujan, así que los widgets usan ventanas transparentes de primer nivel justo encima del fondo: quedan detrás de tus ventanas, pero encima de los iconos del escritorio.
- Si usas otra app de fondos animados (Lively Wallpaper, Wallpaper Engine, Rainmeter…), el panel te avisa, porque las dos se dibujan una encima de la otra.

## 📦 Dependencias

- [NAudio.Wasapi](https://github.com/naudio/NAudio) 2.2.1: captura de audio
- [LRCLIB](https://lrclib.net): letras sincronizadas
