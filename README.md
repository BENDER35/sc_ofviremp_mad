# ofviremp-mad — Cliente para la Oficina Virtual de Empleo (Comunidad de Madrid)

Cliente/script multiplataforma para automatizar gestiones básicas en la **Oficina Virtual de Empleo de la Comunidad de Madrid** (gestión de la demanda de empleo / DARDE).

> ⚠️ **Aviso importante**: Este proyecto **no es oficial** y no está afiliado a la Comunidad de Madrid, al SEPE ni a ningún organismo público. Úsalo bajo tu responsabilidad. Revisa siempre el resultado en la sede oficial. No compartas tus credenciales ni tu certificado.

## Qué permite hacer

- Iniciar sesión con:
  - **Certificado digital** (Camerfirma, FNMT, u otro certificado válido en formato `.pfx`/`.p12`)
  - **DNI electrónico (DNIe)** (vía certificado/PFX o mediante librería PKCS#11 del sistema)
  - **Cl@ve PIN**
  - **Usuario y contraseña** de la Oficina Virtual
- Consultar el **estado de la demanda** (alta, fecha de renovación, próxima renovación, oficina)
- **Renovar la demanda** (sellado DARDE)
- Consultar y solicitar **citas**
- Actualizar **datos personales** (teléfono, email, domicilio, etc.)
- Listar y descargar **documentos** disponibles
- Modo **`--dry-run`** para probar el flujo sin conectar con el portal real

## Plataformas / versiones incluidas

| Versión | Tecnología | Directorio / salida | Estado |
|---|---|---|---|
| Windows (CLI) | .NET 8 (self-contained) | `publish/windows/` | ✅ compilable |
| macOS (CLI) | .NET 8 (self-contained) | `publish/macos/` | ✅ compilable |
| Linux (CLI) | .NET 8 (self-contained) | `publish/linux/` | ✅ compilado/probado |
| Windows (GUI) | .NET MAUI | `src/OficinaEmpleo.Maui` | código fuente + CI |
| macOS (GUI) | .NET MAUI (Mac Catalyst) | `src/OficinaEmpleo.Maui` | código fuente + CI |
| iOS | .NET MAUI | `src/OficinaEmpleo.Maui` | código fuente + CI |
| Android | .NET MAUI | `src/OficinaEmpleo.Maui` | código fuente + CI |

> Nota: La compilación GUI para iOS/macOS requiere macOS con Xcode; Android requiere workload de MAUI + Android SDK; Windows GUI requiere Windows. El repositorio incluye el proyecto MAUI y un workflow de GitHub Actions para generar builds en los runners adecuados. El CLI funciona en Windows/macOS/Linux y se usa como núcleo de automatización.

## Requisitos

- .NET 8 SDK (para compilar)
- Para certificado/DNIe: certificado válido (`.pfx/.p12`) o middleware/DNIe instalado en el sistema
- Para Cl@ve PIN: código PIN vigente de Cl@ve
- Acceso a la Oficina Virtual de Empleo de la Comunidad de Madrid

## Compilación rápida

```bash
# Restaurar y compilar
dotnet build -c Release

# Ejecutar tests
DOTNET_ROLL_FORWARD=Major dotnet test -c Release

# Ejecutar CLI (modo simulación)
dotnet run --project src/OficinaEmpleo.Cli -- status --method usuario --username 12345678A --password miClave --dry-run
```

## Uso del CLI

```bash
ofviremp <comando> [opciones]

Comandos:
  login                 Inicia sesión y verifica credenciales
  status                Consulta el estado de la demanda
  renew                 Renueva la demanda (DARDE)
  appointments          Lista citas
  request-appointment   Solicita cita (--office, --date, --procedure)
  update-data           Actualiza datos (--email, --phone, --address, --postal-code, --municipality)
  list-docs             Lista documentos disponibles
  download-doc          Descarga documento (--document-id, --output)
  list-certs            Lista certificados personales del almacén del sistema
  logout                Cierra sesión
```

### Ejemplos

```bash
# Simulación (no conecta al portal real)
ofviremp status --method usuario --username 12345678A --password miClave --dry-run

# Certificado digital (Camerfirma/FNMT en PFX)
ofviremp renew --method certificado --cert ~/certs/fnmt.pfx --cert-password 1234

# DNIe con PFX
ofviremp status --method dnie --cert ~/certs/dnie.pfx --cert-password 123456

# DNIe con PKCS#11 (Linux/macOS con OpenSC)
ofviremp status --method dnie --dnie-pkcs11 /usr/lib/opensc-pkcs11.so --dnie-pin 123456

# Cl@ve PIN
ofviremp status --method clave-pin --clave-pin 123456

# Solicitar cita
ofviremp request-appointment --method usuario -u 12345678A -p miClave --office "Madrid-Centro" --date 2026-12-20 --procedure "Renovación demanda"

# Actualizar datos
ofviremp update-data --method usuario -u 12345678A -p miClave --email yo@correo.es --phone 600000000

# Salida JSON (para integrar con otros scripts)
ofviremp status --method usuario -u 12345678A -p miClave --dry-run --json
```

## Configuración de endpoints

Los endpoints del portal pueden variar. Se pueden ajustar:

```bash
ofviremp status --base-url "https://oficinaempleo.comunidad.madrid" --login-path "/login" ...
```

También puedes usar el modo `--dry-run` para validar tu flujo de automatización localmente.

## Publicar binarios

```bash
# Windows x64
dotnet publish src/OficinaEmpleo.Cli -c Release -r win-x64 --self-contained true -o publish/windows

# macOS x64
dotnet publish src/OficinaEmpleo.Cli -c Release -r osx-x64 --self-contained true -o publish/macos-x64

# macOS arm64 (Apple Silicon)
dotnet publish src/OficinaEmpleo.Cli -c Release -r osx-arm64 --self-contained true -o publish/macos-arm64

# Linux x64
dotnet publish src/OficinaEmpleo.Cli -c Release -r linux-x64 --self-contained true -o publish/linux
```

## Estructura del proyecto

```
.
├── src/
│   ├── OficinaEmpleo.Core/      # Librería núcleo (auth, cliente, modelos)
│   ├── OficinaEmpleo.Cli/       # CLI multiplataforma (.NET)
│   ├── OficinaEmpleo.Maui/      # App GUI (Windows/macOS/iOS/Android)
│   └── OficinaEmpleo.Tests/     # Tests automatizados
├── docs/                        # Guías y documentación multilingüe
├── scripts/                     # Scripts de publicación/mirror
├── .github/workflows/           # CI y mirror automático
├── README.md
└── LICENSE
```

## Seguridad

- No se almacenan credenciales en disco.
- El modo `--dry-run` permite probar sin exponer datos al portal.
- Los certificados se cargan en memoria para la sesión.
- Recomendación: usa certificado personal/FNMT/Camerfirma o Cl@ve en lugar de contraseña cuando sea posible.
- Revisa el código antes de usarlo con credenciales reales.

## Licencia

MIT (ver `LICENSE`).

---

## Versión para Linux de bajos recursos / equipos antiguos (release aparte)

Se publica una release separada **`v2026.12.20-lowres`** pensada para equipos con pocos recursos o hardware antiguo.

### Artefactos (según el proyecto)
- `*-linux-portable.zip` / `.tar.gz`: paquete portable para Linux (scripts/JAR/binarios incluidos cuando aplica).
- `*_all.deb` / `*_amd64.deb`: paquete Debian/Ubuntu.
- `*-windows-x64.zip`: ejecutable/paquete para Windows x64 (cuando aplica).
- `*-linux-x64.zip`, `*-linux-arm64.zip`, `*-linux-armhf.zip`: binarios Linux (cuando aplica).
- `*.jar`: ejecutable Java (requiere JRE 8+), opción ligera para equipos antiguos.

### Recomendaciones para equipos antiguos / bajos recursos
- Preferir el binario/script/ JAR más simple (menor RAM/CPU).
- En Linux usar `.deb` o el paquete portable `.tar.gz`.
- Evitar modos con historial completo o ejecución paralela masiva; usar opciones de límite cuando existan.
- No requiere GPU ni servicios en segundo plano.
