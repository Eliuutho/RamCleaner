<div align="center">

<img src="installer/RamCleaner.ico" width="96" alt="RamCleaner">

# RamCleaner

**Libera memoria RAM y vigila los picos de CPU en Windows 10/11. Ligero, sin dependencias, en español.**

[![Release](https://img.shields.io/github/v/release/Eliuutho/RamCleaner?style=for-the-badge&logo=github&color=43B7E0&label=Release)](https://github.com/Eliuutho/RamCleaner/releases/latest)
[![Descargas](https://img.shields.io/github/downloads/Eliuutho/RamCleaner/total?style=for-the-badge&color=43B7E0&label=Descargas)](https://github.com/Eliuutho/RamCleaner/releases)
[![Licencia MIT](https://img.shields.io/badge/Licencia-MIT-43B7E0?style=for-the-badge)](LICENSE)
[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=for-the-badge&logo=windows&logoColor=white)](#requisitos)

**[⬇️ Descargar RamCleaner-Setup.exe (última versión)](https://github.com/Eliuutho/RamCleaner/releases/latest/download/RamCleaner-Setup.exe)**

*[English version below](#english)*

</div>

---

## 🚀 Instalación en 1 minuto

1. **Descarga** el instalador: [RamCleaner-Setup.exe](https://github.com/Eliuutho/RamCleaner/releases/latest/download/RamCleaner-Setup.exe).
2. **Doble clic** y sigue el asistente: acepta los términos, elige si quieres que arranque con Windows y pulsa **Instalar**.
3. **Listo.** RamCleaner aparece junto al reloj (bandeja del sistema) mostrando el % de RAM en uso.

No hay que configurar nada más. Si más adelante quieres quitarlo, se desinstala desde **Configuración → Aplicaciones** como cualquier programa.

> **Aviso de SmartScreen.** El instalador no está firmado digitalmente (la firma cuesta dinero), así que Windows puede mostrar *"Windows protegió tu PC"*. Pulsa **Más información → Ejecutar de todas formas**. El código es abierto y puedes revisarlo en este repositorio.

---

## 🖱️ Cómo se usa

Todo se maneja desde el icono de la bandeja, al lado del reloj:

| Acción | Qué hace |
|---|---|
| **Pasar el ratón** por el icono | Muestra la RAM en uso |
| **Limpiar memoria ahora** | Libera RAM al instante |
| **Qué limpiar** | Elige qué zonas de memoria se limpian |
| **Limpieza automática** | Limpia sola al superar un % de RAM o cada cierto tiempo |
| **Iniciar con Windows** | Activa o desactiva el arranque automático |
| **Abrir log** | Ve el historial de limpiezas |
| **Salir** | Cierra RamCleaner |

Cada limpieza muestra una notificación con la memoria liberada.

---

## 📦 Qué incluye el instalador

| Componente | Descripción | ¿Obligatorio? |
|---|---|---|
| **RamCleaner** | El limpiador de RAM con icono en la bandeja | Sí |
| **CpuWatch** | Vigilante en segundo plano: cuando la CPU se dispara, anota en un log qué programas la estaban consumiendo | No, es opcional |

Durante la instalación puedes elegir **Instalación completa** (ambos) o **Solo RamCleaner**.

El desinstalador cierra los programas, elimina las tareas de inicio automático y borra todos los archivos. No deja rastro.

---

## ❓ Preguntas frecuentes

**¿Por qué pide permisos de administrador?**
Para liberar la memoria del sistema Windows exige privilegios elevados. Es la misma razón por la que herramientas como Mem Reduct los piden.

**¿Consume recursos?**
Casi nada. Son dos ejecutables de unos 400 KB que usan las funciones nativas de Windows, sin frameworks ni dependencias externas.

**¿Funciona en Windows 7 u 8?**
No. Requiere Windows 10 o 11 (64 bits). El .NET Framework que usa ya viene incluido en esas versiones.

**¿Y el archivo `instalar-tarea.ps1` que hay en el repositorio?**
Solo sirve para el **modo portable** (usar los `.exe` sueltos sin instalador): crea la tarea programada que arranca RamCleaner con Windows. **Si usaste el instalador no lo necesitas**, el asistente ya se encarga de eso.

**¿Dónde guarda la configuración?**
En la propia carpeta del programa (`config.ini` y `RamCleaner.log`). Al desinstalar se borra todo.

---

## 🛠️ Para desarrolladores

### Compilar los ejecutables

No hace falta Visual Studio. Se compila con el `csc.exe` que trae Windows:

```powershell
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /optimize /codepage:65001 /target:winexe /win32manifest:app.manifest /win32icon:installer\RamCleaner.ico /out:RamCleanerTray.exe RamCleanerTray.cs
& $csc /nologo /optimize /codepage:65001 /target:winexe /win32icon:installer\RamCleaner.ico /out:CpuWatch.exe CpuWatch.cs
```

### Compilar el instalador

Requiere [Inno Setup 6](https://jrsoftware.org/isdl.php). Un solo comando genera el icono, las imágenes del asistente, los exes y el `Setup.exe`:

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

El resultado queda en `installer\Output\RamCleaner-Setup.exe`.

### Estructura

```
RamCleanerTray.cs        Limpiador de RAM (icono de bandeja)
CpuWatch.cs              Vigilante de picos de CPU
app.manifest             Pide elevacion (requireAdministrator)
instalar-tarea.ps1       Solo modo portable: tarea de inicio con Windows
installer/
  RamCleaner.iss         Script de Inno Setup (asistente, EULA, tareas, desinstalador)
  build.ps1              Compila todo y genera el instalador
  make-assets.ps1        Genera RamCleaner.ico y las imagenes del asistente
  tareas.ps1             Lo usa el instalador para crear/quitar las tareas programadas
  EULA.txt / EULA-en.txt Terminos y condiciones que muestra el asistente
  INFO.txt / INFO-en.txt Pantalla de bienvenida del asistente
```

---

<a id="english"></a>

## 🇬🇧 English

**RamCleaner** is a lightweight RAM cleaner and CPU spike watcher for Windows 10/11, written in pure C# with zero dependencies. The UI is in Spanish.

**Install:** download [RamCleaner-Setup.exe](https://github.com/Eliuutho/RamCleaner/releases/latest/download/RamCleaner-Setup.exe), double-click, accept the terms, click *Install*. The tray icon next to the clock shows RAM usage; right-click it to clean, set up auto-clean or toggle start with Windows. Uninstall from *Settings → Apps* like any other program.

The installer is unsigned, so SmartScreen may warn you. Click *More info → Run anyway*.

**Build from source:** the executables compile with the `csc.exe` shipped with Windows (see commands above). The installer is built with `installer\build.ps1` and requires Inno Setup 6.

---

<div align="center">

Hecho por [Eliuutho](https://github.com/Eliuutho) · Licencia [MIT](LICENSE)

</div>
