# Sitio web de MiVisualizador

Sitio de presentación de la app: https://matiblast.github.io/MiVisualizador/

## Partes

| Carpeta / archivo | Qué es |
|---|---|
| `wwwroot/` | El sitio (HTML, CSS y JS sin compilación). Funciona solo en cualquier hosting estático. |
| `Program.cs` | Backend en ASP.NET Core (.NET 8): sirve el sitio y la API. |
| rama `gh-pages` | Copia de `wwwroot/` que publica GitHub Pages. |

### Actualizar el sitio publicado

Después de hacer commit de los cambios en `web/wwwroot` en `main`:

```powershell
git subtree split --prefix web/wwwroot -b gh-pages
git push origin gh-pages
```

GitHub Pages lo publica en uno o dos minutos.

### API

| Ruta | Qué hace |
|---|---|
| `GET /api/health` | Comprueba que el backend está vivo. |
| `GET /api/info` | Estrellas, último cambio y última versión del repo de GitHub (caché de 10 min). |
| `POST /api/feedback` | Guarda una idea o error en `App_Data/feedback.jsonl`. Valida los campos, tiene un campo trampa contra bots y un límite de 5 mensajes cada 10 min por dirección. |
| `GET /api/feedback` | Lista los mensajes. Solo con la cabecera `X-Admin-Token` igual a la variable `ADMIN_TOKEN`; sin esa variable, la ruta no existe. |

Si el sitio está en un hosting estático (GitHub Pages), el JS lo detecta: lee los datos de GitHub directamente y cambia el formulario por un enlace para abrir un issue.

## Probar en tu PC

```powershell
cd web
dotnet run
```

Abre la dirección que aparece (por ejemplo http://localhost:5000). Para leer los mensajes:

```powershell
$env:ADMIN_TOKEN = "una-clave-larga"; dotnet run
curl -H "X-Admin-Token: una-clave-larga" http://localhost:5000/api/feedback
```

Variables opcionales: `GITHUB_TOKEN` (más consultas a GitHub por hora) y `ADMIN_TOKEN`.

## Publicar el backend

GitHub Pages solo sirve archivos estáticos. Para tener el formulario en internet hay que subir el backend a un hosting de .NET (Azure App Service, Render, Railway o un VPS) con una carpeta `App_Data` que no se borre entre despliegues.
