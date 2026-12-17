# Guía didáctica — ofviremp-mad

Esta guía explica paso a paso cómo usar el cliente para la Oficina Virtual de Empleo de la Comunidad de Madrid.

## 1. ¿Qué es esto?

Es un programa (script/cliente) que te ayuda a realizar gestiones básicas de la demanda de empleo (DARDE) desde la terminal o desde la app gráfica, sin tener que repetir manualmente los pasos en el navegador.

## 2. Requisitos previos

- Un medio de identificación válido:
  - Certificado digital (FNMT, Camerfirma, etc.) en formato `.pfx` o `.p12`, o instalado en el sistema.
  - DNI electrónico (DNIe) y lector + PIN, o certificado exportado.
  - Cl@ve PIN (app Cl@ve o código vigente).
  - Usuario y contraseña de la Oficina Virtual de Empleo.
- Conexión a Internet.
- (Para compilar) .NET 8 SDK.

## 3. Conceptos básicos

- **Demanda de empleo (DARDE)**: es tu inscripción como demandante de empleo. Debe renovarse periódicamente (normalmente cada 90 días, según el calendario que te indiquen).
- **Renovar demanda**: "sellar el paro" / renovar la demanda para mantenerla activa.
- **Cita previa**: reserva para ser atendido en una oficina.
- **Certificado digital**: archivo o tarjeta que identifica a una persona ante la administración.

## 4. Paso a paso (CLI)

### 4.1 Probar sin riesgo (modo simulación)

```bash
dotnet run --project src/OficinaEmpleo.Cli -- status --method usuario --username 12345678A --password miClave --dry-run
```

Esto NO conecta con el portal real. Sirve para comprobar que el programa funciona.

### 4.2 Consultar estado de la demanda (real)

```bash
ofviremp status --method usuario --username TU_USUARIO --password TU_CONTRASEÑA
```

### 4.3 Renovar la demanda

```bash
ofviremp renew --method certificado --cert /ruta/a/tu_certificado.pfx --cert-password TU_CLAVE
```

### 4.4 Usar DNIe

Opción A (certificado/PFX):
```bash
ofviremp status --method dnie --cert /ruta/dnie.pfx --cert-password TU_PIN
```

Opción B (PKCS#11, Linux con OpenSC):
```bash
ofviremp status --method dnie --dnie-pkcs11 /usr/lib/opensc-pkcs11.so --dnie-pin TU_PIN
```

### 4.5 Usar Cl@ve PIN

```bash
ofviremp status --method clave-pin --clave-pin TU_CODIGO_PIN
```

### 4.6 Solicitar cita

```bash
ofviremp request-appointment --method usuario -u TU_USUARIO -p TU_CONTRASEÑA \
  --office "Madrid-Alcobendas" --date 2026-12-20 --procedure "Atención demanda"
```

### 4.7 Descargar documentos

```bash
ofviremp list-docs --method usuario -u TU_USUARIO -p TU_CONTRASEÑA
ofviremp download-doc --method usuario -u TU_USUARIO -p TU_CONTRASEÑA --document-id doc_1 --output ./darde.pdf
```

## 5. Paso a paso (App gráfica)

1. Abre la app "Oficina Empleo Madrid".
2. Selecciona el método de acceso.
3. Rellena los campos necesarios.
4. Marca "Modo simulación" para la primera prueba.
5. Pulsa "Iniciar sesión".
6. Usa los botones de gestiones (estado, renovar, citas, documentos).
7. Revisa el panel de resultado.

## 6. Solución de problemas

- **"Credenciales o certificado rechazados"**: revisa usuario/contraseña, vigencia del certificado y que el PIN sea correcto.
- **"El certificado ha caducado"**: renueva tu certificado (FNMT/Camerfirma) o usa otro método.
- **"No se encontró la librería PKCS#11"**: instala OpenSC/middleware del DNIe y comprueba la ruta.
- **Error de conexión / timeout**: comprueba Internet, la URL base (`--base-url`) y si el portal está en mantenimiento.
- **El portal cambió**: ajusta `--base-url` y `--login-path` o actualiza el cliente.

## 7. Buenas prácticas de seguridad

- No guardes contraseñas en scripts compartidos.
- Usa `--dry-run` antes de una operación real.
- Prefiere certificado/Cl@ve frente a usuario y contraseña.
- No ejecutes el programa en equipos públicos.
- Cierra sesión al terminar.
