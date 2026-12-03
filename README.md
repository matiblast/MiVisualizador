# MiVisualizador

Visualizador de música para el escritorio de Windows 11 (WPF, .NET 8). Captura el audio del sistema y lo dibuja con efectos (Orb, Vinyl, Waterfall, Scope, Particles, Terrain, Meters, Starfield, etc.), además de widgets: reproduciendo ahora, letras, reloj, calendario, estadísticas del sistema y de escucha.

## Requisitos

- Windows 10/11 (build 19041 o superior)
- SDK de .NET 8

## Compilar y ejecutar

```
dotnet build MiVisualizador/MiVisualizador.csproj -c Release -o _build
dotnet _build/MiVisualizador.dll
```

O simplemente `Ejecutar.cmd` (compila la primera vez y lanza la app sin consola). El panel se abre desde el icono de la bandeja; `Ctrl+Alt+F` alterna la pantalla completa.

## Opciones de prueba

- `--panelshots <carpeta>`: guarda el panel en PNG
- `--fxshots <carpeta> id1,id2 ancho alto`: dibuja cada modo de esos efectos en PNG
- `--trywidgets salida.png`: abre los widgets unos segundos y captura la pantalla
