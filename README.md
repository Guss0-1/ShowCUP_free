# CupSHOW Libre

Software de escritorio **gratuito, de código abierto, 100% en español y local (sin nube ni licencias)** para impresoras de imágenes comestibles en tortas, cupcakes, galletas, macarons y bebidas, diseñado para operar con controladoras **HP DeskJet 1110 series** y elevadores motorizados por puerto serie **COM**.

> **Aviso:** Este es un proyecto independiente de código abierto reescrito desde cero. No está afiliado, patrocinado ni respaldado por HP Inc. ni por fabricantes comerciales de impresoras de alimentos.

---

## Características Principales

- **Sin login ni suscripciones:** Abre directamente el área de trabajo, 100% offline.
- **Controladora HP DeskJet 1110 series (GDI+ nativo):**
  - Precisión milimétrica real (`1/100 in` sin distorsión de márgenes).
  - **Antirreflejo / Anti-Ghosting:** Genera una línea guía tenue (`#E1E1E1`) 15 mm antes del primer píxel con tinta para estabilizar el cabezal de la HP 1110 y evitar doble impresión.
  - Limpieza automática de borde circular y rotación global (`0°`, `90°`, `180°`, `270°`).
  - **Hoja de Calibración integrada** para alinear tu bandeja física sobre papel común antes de imprimir tortas reales.
- **Elevador Motorizado Automático (Puerto Serie COM):**
  - Protocolo serie `9600 8N1` (`#loca`, `#up`) con detección de estado (`loca_bottom`, `loca_mid`, `loca_up`, `loca_top`, `loca_work`), botón **Probar Elevador** y respaldo de confirmación manual.
- **7 Modos de Impresión Calibrables en Milímetros:**
  1. **1 Torta / Taza grande** (circular, Ø 100 mm por defecto)
  2. **4 Tazas (2×2)** (circular, 4 posiciones independientes)
  3. **9 Tazas (3×3)** (circular, 9 posiciones independientes)
  4. **Cuadrada** (70 × 70 mm por defecto)
  5. **Hoja A4 / Torta Rectangular** (203 × 290 mm por defecto)
  6. **12 Huecos (3×4)** (circular, 12 posiciones independientes)
  7. **40 Huecos (5×8)** (circular, asignación por filas de 5 huecos)
- **Editor Visual y Galerías Locales:**
  - Arrastrar, zoom (`+`/`-` y rueda del mouse), rotar `90°`, capas acumulables (foto + marco PNG transparente + texto) y *Drag & Drop* desde Windows.
  - Modo **Color** y filtro **Tono Café** (paleta de 18 tonos comestibles).
  - Generador de texto horizontal/vertical con 12 colores rápidos + selector libre.
  - Galerías locales editables: **Materiales**, **Subidas**, **Frases / Aleatorio** y **Plantillas**.
- **Envío de Fotos por Código QR vía Wi-Fi (100% Gratis):**
  - Servidor HTTP local integrado (no requiere permisos de Administrador) con codificador QR propio.
  - Los clientes escanean el QR desde su celular conectados al mismo Wi-Fi y envían su foto directo a la cola de impresión.

---

## Instalación (Usuarios)

Descargá la última versión desde la sección **Releases** del repositorio:

- **Instalador recomendado (`Instalador_CupShowLibre.exe`):** Asistente gráfico en español que instala la aplicación en tu usuario (sin pedir permisos de Administrador), crea accesos directos en el Escritorio y Menú Inicio, y agrega desinstalador en Windows.
- **Versión Portable (`CupShowLibre.exe`):** Un único archivo ejecutable; copialo a cualquier carpeta o pendrive y ejecutalo con doble clic.

### Requisitos
- Windows 7 / 8 / 10 / 11 (.NET Framework 4.x ya incluido en Windows).
- Driver de tu impresora **HP DeskJet 1110 series** (o cualquier impresora instalada en Windows).
- Driver USB-Serial (ej. CH340/FTDI) si tu equipo usa elevador motorizado por puerto COM.

---

## Compilación desde Código Fuente (Desarrolladores)

No necesitás instalar Visual Studio ni SDKs externos: compila directamente con el compilador `.NET Framework 4.x` (`csc.exe`) incluido en Windows.

```powershell
# Compilar solo la aplicación portable (CupShowLibre.exe)
powershell -ExecutionPolicy Bypass -File .\build.ps1

# Compilar la aplicación + instalador autocontenido (Instalador_CupShowLibre.exe)
powershell -ExecutionPolicy Bypass -File .\installer\build_installer.ps1
```

---

## Primer Uso y Calibración

1. Abrí **CupSHOW Libre** y hacé clic en **Config.** (abajo a la derecha).
2. Seleccioná tu impresora **HP DeskJet 1110 series**.
3. Seleccioná el **puerto COM** del elevador y hacé clic en **Probar Elevador** para comprobar que la bandeja sube correctamente (si tu equipo es manual, dejá *Manual (Sin COM)*).
4. Elegí tu modo de bandeja, ajustá si hace falta `X`, `Y` o `Diámetro` en milímetros, y usá **Imprimir Hoja de Calibración** sobre una hoja A4 común para validar la alineación exacta.
5. Para recibir fotos de clientes, hacé clic en el **Código QR** (arriba a la izquierda del editor) para ampliarlo en pantalla.

---

## Estructura del Proyecto

```text
├── build.ps1                      # Compilador de CupShowLibre.exe e ícono
├── installer/
│   ├── InstallerApp.cs            # Asistente gráfico instalador y desinstalador
│   └── build_installer.ps1        # Genera Instalador_CupShowLibre.exe autocontenido
├── src/
│   ├── Program.cs                 # Punto de entrada
│   ├── AppSettings.cs             # Configuración XML segura de los 7 modos
│   ├── ImageProcessor.cs          # Filtro Tono Café, recortes, texto y detección de tinta
│   ├── PrinterEngine.cs           # Motor GDI+ HP DJ 1110 + Anti-Ghosting + Calibración
│   ├── ElevatorController.cs      # Controlador Serie COM 9600 8N1
│   ├── QrEncoder.cs               # Generador QR ISO/IEC 18004 puro en C#
│   ├── LocalUploadServer.cs       # Servidor HTTP Wi-Fi local endurecido
│   ├── StarterAssets.cs           # Recursos iniciales libres (materiales, marcos, frases)
│   ├── FormMain.cs                # Ventana principal y editor
│   ├── FormSetting.cs             # Ventana de configuración y calibración
│   ├── FormTrayComposer.cs        # Compositores 4/9/12/40 posiciones
│   └── FormQRCode.cs              # Ventana de QR ampliado
├── .github/workflows/build.yml    # CI/CD automático para compilar y publicar Releases
├── SECURITY.md                    # Política y controles de seguridad
└── LICENSE                        # Licencia MIT
```

---

## Seguridad

El servidor QR local y la persistencia fueron diseñados bajo principios *Secure by Default* (sin telemetría, sin auto-actualizador remoto inseguro, validación de *magic bytes* en imágenes, eliminación de metadatos EXIF, token de sesión rotativo, *rate-limiting* por IP y protección XXE en XML). Más detalles en [SECURITY.md](SECURITY.md).

---

## Licencia

Distribuido bajo licencia **MIT**. Consultá [LICENSE](LICENSE) para más información.
