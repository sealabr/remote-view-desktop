<div align="center">

<img src="docs/icon.png" alt="RemoteView icon: a monitor with a cursor on a blue background" width="128" height="128">

# RemoteView

**Access and control another computer at home or in the office, directly over the local network.**

No account, no sign-up, and no internet server.

![Windows 10](https://img.shields.io/badge/Windows-10-0E8EE9)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4)
![C#](https://img.shields.io/badge/C%23-WinForms-239120)

[Features](#features) · [How to use](#how-to-use) · [Internal key](#internal-key) · [Host mode](#host-mode) · [Build](#build) · [Troubleshooting](#troubleshooting) · [Security](#security)

</div>

---

RemoteView is a remote access app for Windows. Open the same program on both computers, pick the other one from the list, and its screen appears in front of you. You use the mouse and keyboard as if you were sitting there.

<a id="features"></a>

## ✨ Features

- 🖱️ **Full control** with mouse, scrolling, and keyboard.
- 🔎 **Automatic discovery** of available computers on the network.
- ⚡ **Light streaming:** only the parts of the screen that changed are sent.
- 🔤 **Sharp text:** areas that stay still get higher quality right after.
- 🎛️ **In-session controls** for quality, speed, and scale, with live frame rate and network usage.
- 🖥️ **Multiple monitors:** share one screen or all of them together.
- 📋 **Shared clipboard** to copy text from one computer to the other.
- 📌 **Host mode**, which opens straight to the Windows tray.
- 🛡️ **Firewall set up automatically:** the app opens its own ports in Windows Firewall.

## 📋 Before you start

- Two computers with **Windows 10**.
- Both on the **same local network**, by cable or Wi-Fi.
- **Administrator** permission on both.
- The same version of `RemoteView.exe` on both.
- The internal key, generated the first time the app is opened. It is **not included** in the repository or in the executable.

<a id="how-to-use"></a>

## 🚀 How to use

### 1. Open the app on the first computer

Double-click `RemoteView.exe` and accept the Windows administrator prompt.

**On the first run, RemoteView generates the internal key by itself.** Until you open the app, that key does not exist. It is stored in the `RemoteView.key` file, in the same folder as the executable.

### 2. Pair the computers (first time only)

RemoteView uses this **internal key** to recognize your computers. Both need the same key.

1. On the first computer, click **Copiar chave interna**.
2. Take that text to the second computer and copy it there.
3. On the second computer, open `RemoteView.exe` and click **Colar chave interna**.

> [!TIP]
> Another way: after opening the app once on the first computer, copy the whole folder to the second one, including the `RemoteView.key` file.

### 3. Open the app on the second computer

If you have not opened it yet, double-click `RemoteView.exe` on the second computer and accept the administrator prompt. Both computers are now available on the network.

### 4. Connect

On the computer you will control from, choose the other one under **Computadores disponíveis** and click **Conectar**. You can also double-click the name, or type the computer name or IP.

The main window goes to the tray on both computers. To open it again, click the icon near the clock.

### During the session

| Action | How |
| --- | --- |
| Show or hide the controls | Click the blue arrow at the top of the screen |
| Enter or leave full screen | <kbd>F11</kbd> |
| Leave full screen | <kbd>Esc</kbd> |
| End the session | **Desconectar**, in the controls |

Each click on the buttons below moves to the next option:

| Control | Options | Default |
| --- | --- | --- |
| **Qualidade** | baixa, média, alta | baixa |
| **Velocidade** | normal (15), alta (30), máxima (60 fps) | alta |
| **Escala** | 100%, 75%, 50% | 100% |

When nothing moves on the other computer, the bar shows **Tela parada**. That is normal and saves network usage.

<a id="internal-key"></a>

## 🔑 Internal key

The key is **not on GitHub** and **does not come ready** inside `RemoteView.exe`. The app itself creates a random key the first time it is run.

### Generate the key for the first time

1. Put `RemoteView.exe` in a folder.
2. Double-click it and accept the administrator prompt.
3. Check that the `RemoteView.key` file appeared next to the executable. That file is the key.
4. Click **Copiar chave interna** if you want to take the key to the other computer.

If `RemoteView.key` does not exist yet, the app has not been opened in that folder.

### Generate another key

The app has no button to replace the key. To create a new one:

1. Close RemoteView on both computers.
2. Delete **every** copy of the old key:
   - `RemoteView.key`, next to each `RemoteView.exe`
   - `%LOCALAPPDATA%\RemoteView\internal.key`
3. Open `RemoteView.exe` again on the first computer. It generates a new key.
4. Click **Copiar chave interna**.
5. On the second computer, open the app and click **Colar chave interna**.

If any copy of the old key is left, the app reuses that key instead of creating another one.

<a id="host-mode"></a>

## 📌 Host mode

For the computer that will wait for connections, use the `--host` argument. The app opens straight to the tray, without showing the window.

```powershell
.\RemoteView.exe --host
```

To open it with a double-click, create a file named `RemoteView Host.cmd` in the same folder as the executable, with this content:

```bat
@echo off
start "" "%~dp0RemoteView.exe" --host
```

In this mode, closing the window only hides it. To quit the app, right-click the tray icon and choose **Sair**.

<a id="build"></a>

## 🛠️ Build

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). In the project folder, run:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

The result is a single file, `publish\RemoteView.exe`, which works even on computers without .NET installed.

After building, **run `RemoteView.exe` once**. Only then is the internal key generated and the `RemoteView.key` file appears next to the executable.

To build during development:

```powershell
dotnet build -c Release
```

That version is in `bin\Release\net8.0-windows\` and needs .NET 8 and the other files in the folder to open.

<details>
<summary><strong>Code layout</strong></summary>

| File | What it does |
| --- | --- |
| `Program.cs` | Starts the app and reads the `--host` argument |
| `MainForm.cs` | Main window and tray icon |
| `SessionForm.cs` | Remote session window |
| `HostService.cs` | Side of the computer being controlled |
| `ViewerSession.cs` | Side of the person controlling |
| `Discovery.cs` | Discovery of computers on the network |
| `Protocol.cs` | Messages exchanged between the computers |
| `ScreenCapture.cs` | Screen capture |
| `FrameEncoder.cs` | Detects and compresses what changed on the screen |
| `FrameCanvas.cs` | Assembles and draws the received image |
| `InputInjector.cs` | Applies mouse and keyboard on the controlled computer |
| `InternalKey.cs` | Internal key and authentication |
| `Firewall.cs` | Opens ports in Windows Firewall |
| `Lan.cs` | Checks local network addresses |
| `Native.cs` | Calls to the Windows API |
| `Theme.cs` | Interface colors, fonts, and style |

</details>

<a id="troubleshooting"></a>

## 💡 Troubleshooting

<details>
<summary><strong>The other computer does not appear in the list</strong></summary>

- Check that both are on the same network and that RemoteView is open.
- Check that both have the same internal key. The list only shows paired computers.
- Try typing the IP shown in the window of the other computer.

</details>

<details>
<summary><strong>"Falha na conexão" appears</strong></summary>

- If the **Ficar disponível** button appears on the other computer, remote access is off. Click it to turn it on.
- Only one person can control each computer at a time. End the other session, if there is one.
- If you use antivirus software with its own firewall, allow RemoteView there, or open ports **47821 (TCP)** and **47822 (UDP)**.

</details>

<details>
<summary><strong>"Chave interna diferente" appears</strong></summary>

Repeat the [pairing](#how-to-use) with **Copiar chave interna** and **Colar chave interna**. If the key does not exist yet, run the app once to generate it. The steps are in [Internal key](#internal-key).

</details>

<details>
<summary><strong>I cannot find the RemoteView.key file</strong></summary>

That file is created only after `RemoteView.exe` is opened for the first time. Run the app, accept the administrator prompt, and look in the executable folder again. The steps are in [Internal key](#internal-key).

</details>

<details>
<summary><strong>The image is slow or stuttering</strong></summary>

- Open the controls and lower **Escala** to 75% or 50%.
- Check that **Velocidade** is set to **alta** or **máxima**.
- If possible, use a network cable or move closer to the router.

</details>

<details>
<summary><strong>I cannot find the tray icon</strong></summary>

Click the **^** arrow near the Windows clock. You can also open `RemoteView.exe` again, without `--host`, to bring the window back.

</details>

<a id="security"></a>

## 🔒 Security

> [!WARNING]
> **Use RemoteView only on trusted networks.** The connection is authenticated, but the data travels **without encryption**. That includes the screen image, what you type, and copied text.

- **Keep the internal key like a password.** Anyone who has the key and is on your network can control any computer with RemoteView open, with administrator privileges and without asking for confirmation.
- The key is generated only when the app is run. It is not part of the code published on GitHub.
- Do not publish `RemoteView.key` or share the folder that contains that file. It is already in `.gitignore`.
- The app only accepts connections from local network addresses.
- The **RemoteView TCP** and **RemoteView UDP** rules stay in Windows Firewall after the app is closed. If you stop using it, you can remove them.

## 🚧 Limitations

- Works only on the local network, with private IPv4 addresses (`10.x`, `172.16-31.x`, `192.168.x`) or `169.254.x`.
- The lock screen and Windows permission prompts (UAC) cannot be controlled remotely.
- The Windows key and <kbd>Alt</kbd> + <kbd>Tab</kbd> act on the local computer.
- The shared clipboard accepts text only.
- One session at a time on each controlled computer.

---

<div align="center">
Made with C# .NET 8 and Windows Forms.
</div>
