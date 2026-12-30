<div align="center">

<img src="docs/icon.png" alt="Ícone do RemoteView: um monitor com um cursor sobre fundo azul" width="128" height="128">

# RemoteView

**Acesse e controle outro computador da sua casa ou do seu escritório, direto pela rede local.**

Sem conta, sem cadastro e sem servidor na internet.

![Windows 10](https://img.shields.io/badge/Windows-10-0E8EE9)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4)
![C#](https://img.shields.io/badge/C%23-WinForms-239120)

[Recursos](#recursos) · [Como usar](#como-usar) · [Modo host](#modo-host) · [Compilar](#compilar) · [Problemas comuns](#problemas-comuns) · [Segurança](#seguranca)

</div>

---

O RemoteView é um aplicativo de acesso remoto para Windows. Você abre o mesmo programa nos dois computadores, escolhe o outro na lista e pronto: a tela dele aparece na sua frente, e você usa o mouse e o teclado como se estivesse lá.

<a id="recursos"></a>

## ✨ Recursos

- 🖱️ **Controle completo** com mouse, rolagem e teclado.
- 🔎 **Descoberta automática** dos computadores disponíveis na rede.
- ⚡ **Transmissão leve:** só as partes da tela que mudaram são enviadas.
- 🔤 **Texto nítido:** o que fica parado na tela ganha mais qualidade logo em seguida.
- 🎛️ **Ajustes durante a sessão** de qualidade, velocidade e escala, com a taxa de quadros e o uso da rede em tempo real.
- 🖥️ **Vários monitores:** compartilhe uma tela específica ou todas juntas.
- 📋 **Área de transferência compartilhada** para copiar texto de um computador para o outro.
- 📌 **Modo host**, que abre direto na bandeja do Windows.
- 🛡️ **Firewall configurado sozinho:** o aplicativo libera as próprias portas no Firewall do Windows.

## 📋 Antes de começar

- Dois computadores com **Windows 10**.
- Os dois na **mesma rede local**, por cabo ou Wi-Fi.
- Permissão de **administrador** nos dois.
- A mesma versão do `RemoteView.exe` nos dois.

<a id="como-usar"></a>

## 🚀 Como usar

### 1. Abra o aplicativo nos dois computadores

Dê dois cliques em `RemoteView.exe` e aceite o pedido de administrador do Windows. O computador já fica disponível na rede.

### 2. Pareie os computadores (só na primeira vez)

O RemoteView usa uma **chave interna** para reconhecer os seus computadores. Os dois precisam ter a mesma chave.

1. No primeiro computador, clique em **Copiar chave interna**.
2. Leve esse texto até o segundo computador e copie lá.
3. No segundo computador, clique em **Colar chave interna**.

> [!TIP]
> Outro jeito: abra o aplicativo uma vez no primeiro computador e depois copie a pasta inteira para o segundo, incluindo o arquivo `RemoteView.key` que aparece ao lado do executável.

### 3. Conecte

No computador de onde você vai controlar, escolha o outro em **Computadores disponíveis** e clique em **Conectar**. Também dá para dar dois cliques no nome ou digitar o nome ou o IP do computador.

A janela principal vai para a bandeja nos dois computadores. Para abrir de novo, clique no ícone perto do relógio.

### Durante a sessão

| Ação | Como fazer |
| --- | --- |
| Mostrar ou esconder os controles | Clique na seta azul no topo da tela |
| Entrar ou sair da tela cheia | <kbd>F11</kbd> |
| Sair da tela cheia | <kbd>Esc</kbd> |
| Encerrar a sessão | **Desconectar**, nos controles |

Cada clique em um dos botões abaixo passa para a próxima opção:

| Controle | Opções | Padrão |
| --- | --- | --- |
| **Qualidade** | baixa, média, alta | baixa |
| **Velocidade** | normal (15), alta (30), máxima (60 quadros/s) | alta |
| **Escala** | 100%, 75%, 50% | 100% |

Quando nada se mexe no outro computador, a barra mostra **Tela parada**. Isso é normal e economiza rede.

<a id="modo-host"></a>

## 📌 Modo host

Para o computador que vai ficar esperando conexões, use o parâmetro `--host`. O aplicativo abre direto na bandeja, sem mostrar a janela.

```powershell
.\RemoteView.exe --host
```

Para abrir com dois cliques, crie um arquivo chamado `RemoteView Host.cmd` na mesma pasta do executável, com este conteúdo:

```bat
@echo off
start "" "%~dp0RemoteView.exe" --host
```

Nesse modo, fechar a janela só a esconde. Para encerrar o aplicativo, clique com o botão direito no ícone da bandeja e escolha **Sair**.

<a id="compilar"></a>

## 🛠️ Compilar

Você precisa do [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Na pasta do projeto, rode:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

O resultado é um único arquivo, `publish\RemoteView.exe`, que funciona mesmo em computadores sem o .NET instalado.

Para compilar durante o desenvolvimento:

```powershell
dotnet build -c Release
```

Essa versão fica em `bin\Release\net8.0-windows\` e precisa do .NET 8 e dos outros arquivos da pasta para abrir.

<details>
<summary><strong>Organização do código</strong></summary>

| Arquivo | O que faz |
| --- | --- |
| `Program.cs` | Inicia o aplicativo e lê o parâmetro `--host` |
| `MainForm.cs` | Janela principal e ícone da bandeja |
| `SessionForm.cs` | Janela da sessão remota |
| `HostService.cs` | Lado do computador controlado |
| `ViewerSession.cs` | Lado de quem controla |
| `Discovery.cs` | Descoberta de computadores na rede |
| `Protocol.cs` | Mensagens trocadas entre os computadores |
| `ScreenCapture.cs` | Captura da tela |
| `FrameEncoder.cs` | Detecta e comprime o que mudou na tela |
| `FrameCanvas.cs` | Monta e desenha a imagem recebida |
| `InputInjector.cs` | Aplica mouse e teclado no computador controlado |
| `InternalKey.cs` | Chave interna e autenticação |
| `Firewall.cs` | Liberação das portas no Firewall do Windows |
| `Lan.cs` | Verificação de endereços da rede local |
| `Native.cs` | Chamadas à API do Windows |
| `Theme.cs` | Cores, fontes e estilo da interface |

</details>

<a id="problemas-comuns"></a>

## 💡 Problemas comuns

<details>
<summary><strong>O outro computador não aparece na lista</strong></summary>

- Confira se os dois estão na mesma rede e com o RemoteView aberto.
- Confira se os dois têm a mesma chave interna. A lista só mostra computadores pareados.
- Tente digitar o IP que aparece na janela do outro computador.

</details>

<details>
<summary><strong>Aparece "Falha na conexão"</strong></summary>

- Se o botão **Ficar disponível** aparecer no outro computador, o acesso está desligado. Clique nele para ligar.
- Só uma pessoa pode controlar cada computador por vez. Encerre a outra sessão, se houver.
- Se você usa um antivírus com firewall próprio, libere nele o RemoteView ou as portas **47821 (TCP)** e **47822 (UDP)**.

</details>

<details>
<summary><strong>Aparece "Chave interna diferente"</strong></summary>

Refaça o [pareamento](#como-usar) com **Copiar chave interna** e **Colar chave interna**.

</details>

<details>
<summary><strong>A imagem está lenta ou travando</strong></summary>

- Abra os controles e reduza a **Escala** para 75% ou 50%.
- Confira se a **Velocidade** está em **alta** ou **máxima**.
- Se possível, use cabo de rede ou fique mais perto do roteador.

</details>

<details>
<summary><strong>Não encontro o ícone na bandeja</strong></summary>

Clique na setinha **^** perto do relógio do Windows. Você também pode abrir o `RemoteView.exe` de novo, sem `--host`, para trazer a janela de volta.

</details>

<a id="seguranca"></a>

## 🔒 Segurança

> [!WARNING]
> **Use o RemoteView apenas em redes de confiança.** A conexão é autenticada, mas os dados trafegam **sem criptografia**. Isso inclui a imagem da tela, o que você digita e o texto copiado.

- **Guarde a chave interna como uma senha.** Quem tiver a chave e estiver na sua rede consegue controlar qualquer computador com o RemoteView aberto, com privilégios de administrador e sem pedir confirmação.
- Não publique o `RemoteView.key` nem compartilhe a pasta que contém esse arquivo. Ele já está no `.gitignore`.
- O aplicativo só aceita conexões de endereços de rede local.
- As regras **RemoteView TCP** e **RemoteView UDP** continuam no Firewall do Windows depois que o aplicativo é fechado. Se parar de usar, você pode removê-las.

## 🚧 Limitações

- Funciona somente na rede local, com endereços IPv4 privados (`10.x`, `172.16-31.x`, `192.168.x`) ou `169.254.x`.
- A tela de bloqueio e os avisos de permissão do Windows (UAC) não podem ser controlados remotamente.
- A tecla Windows e o <kbd>Alt</kbd> + <kbd>Tab</kbd> agem no computador local.
- A área de transferência compartilhada aceita apenas texto.
- Uma sessão por vez em cada computador controlado.

---

<div align="center">
Feito em C# com .NET 8 e Windows Forms.
</div>
