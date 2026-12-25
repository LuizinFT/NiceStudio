# NiceStudio

**Versão 1.2.3 · Release 2026.12.23**

Esta versão corrige a seleção visual das paletas de Script e Layout para destacar somente a opção atual, remove a instrução redundante abaixo do controle de fontes e mantém a compatibilidade com RbxDesignFoundations 6.4.0.

Aplicativo para personalizar a **interface do próprio Roblox Studio** (painéis, abas, menus, diálogos, textos e botões), não a aparência de jogos ou experiências.

## Pastas por sistema operacional

- **Windows/** — contém `NiceStudio.exe` e seu arquivo de configuração `NiceStudio.exe.config`. Execute o aplicativo por essa pasta.
- **Linux/** — contém o aplicativo Linux nativo em Rust (interface e núcleo), o código-fonte Cargo, o instalador de atalho POSIX e as instruções. O pacote de execução não requer Python nem Tkinter; usa X11/XWayland ou Wayland e os diálogos do XDG Desktop Portal quando disponíveis.

Os arquivos-fonte ficam em `src`, os temas de reserva em `fallback`, a biblioteca nativa em `lib` e os mods em `Mods`. Versões antigas dos executáveis ficam em `backups/executables`, e ferramentas de teste ficam em `tools`. O script `build.ps1` gera o aplicativo em `Windows/NiceStudio.exe`.

### Após clonar o repositório no Windows

A pasta `Mods` é versionada uma única vez na raiz. O executável em `Windows/NiceStudio.exe` procura os mods em `Windows/Mods`; por isso, depois de clonar, execute uma vez:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\setup-windows-links.ps1
```

O script cria a junção `Windows/Mods` → `Mods` sem duplicar os arquivos. Ele não sobrescreve uma pasta existente.

## Verificação na primeira abertura

Na inicialização, o NiceStudio verifica Windows 10/11 de 64 bits, Microsoft .NET Framework 4.8 Runtime, uma instalação válida do Roblox Studio e os recursos internos incorporados ao executável. Se algum requisito estiver ausente, a tela inicial é substituída por **Arquivos Necessários Pendentes** e a lista mostra o que falta.

O botão **Instalar elementos automaticamente** baixa os instaladores diretamente das fontes oficiais e inicia a instalação. O .NET Framework pode solicitar autorização do Windows (UAC) e reinicialização. A instalação do Roblox Studio abre o instalador oficial; conclua as etapas exibidas e use **Verificar novamente** para continuar. Se não houver internet, a instalação for cancelada ou o Windows não for compatível, a tela informa o que fazer.

O Visual Studio Build Tools / compilador C# é **opcional** e serve somente para recompilar o projeto. Não é necessário para executar o NiceStudio. O executável já inclui a biblioteca `libzstd` e os temas de reserva; não é preciso instalar um pacote Visual C++ separado para essa biblioteca.

## Como usar

1. Feche o Roblox Studio para aplicar/restaurar temas (o app nunca mata o Studio por conta própria — salvar projetos é com você; a aba **Mods** não exige fechar o Studio).
2. Abra **Windows/NiceStudio.exe**. A tela inicial oferece os atalhos **Cores dos scripts**, **Mods** e **Fontes**.
3. Use as abas fixas **Bem vindo**, **Cores dos scripts**, **Mods** e **Fontes** logo abaixo do cabeçalho para alternar entre as páginas, como em uma barra de documentos.
4. Na página **Cores dos scripts**, escolha um **esquema de cores** para o editor de scripts no painel central (Roblox Padrão, Monokai, Dracula, One Dark, Nord, Solarized, Gruvbox, GitHub Light, Catppuccin, VS Code…) ou ajuste cada cor individualmente na lista lateral — busca, filtro por grupo e “Só modificadas” ajudam. A prévia à direita mostra um trecho de código Luau com as cores atuais.
5. As cores do editor de scripts valem para todos os presets internos do tema e são compartilhadas entre o tema escuro e o tema claro (o seletor de tema base e de cor de destaque da interface foi substituído por esse personalizador).
6. Salve/abra temas (o arquivo guarda também o esquema de cores dos scripts) ou exporte o pacote Linux/Vinegar.
7. Clique em **Aplicar tema** e reabra o Studio. Os controles de aplicação/restauração ficam no rodapé da página Cores dos scripts.

### Página Fontes

A aba **Fontes** define a fonte e o estilo das letras das palavras do Roblox Studio (por exemplo, **Times New Roman**, **Regular**, **Negrito**, **Itálico** ou **Negrito + Itálico**):

- A lista mostra as fontes instaladas no Windows com cada nome desenhado na própria fonte e tem busca.
- A prévia tipográfica mostra como o texto e o código ficarão.
- **Aplicar fonte ao Studio** (com o Studio fechado) substitui os arquivos `BuilderSans`, `BuilderMono`, `BuilderExtended` e `FiraMono` das pastas `StudioFonts\` e `content\fonts\` da versão instalada pela fonte escolhida e reescreve as entradas `QFont` (barra de comandos, interface e saída) do `%LOCALAPPDATA%\Roblox\GlobalSettings_13.xml`.
- Os originais ficam guardados em `%LOCALAPPDATA%\StudioChroma\fonts-backup\<versão>\`; **Restaurar fontes originais** devolve tudo ao padrão.
- A escolha de fonte/estilo fica salva no perfil, mas nada é alterado no Studio até você clicar em **Aplicar fonte ao Studio**.

### Limite de CPU do Roblox Studio (20%)

O monitor de fundo do NiceStudio (`Windows\\NiceStudio.exe --mods-watch`) fica sempre ativo — é iniciado junto com o Windows via HKCU Run e uma única instância é garantida por mutex — e limita o uso de CPU do `RobloxStudioBeta.exe` a **20% do total do computador**:

- No Windows, cada processo do Studio é associado a um **Job Object** com `CpuRateControl` em limite rígido de 20% (`CpuRate = 2000`) e prioridade `BelowNormal`; se o Job Object não puder ser atribuído, um governador adaptativo mede o tempo de CPU e suspende/retoma o processo.
- No utilitário Linux/Vinegar, o limite é aplicado por amostragem de `/proc/stat` e `/proc/<pid>/stat` com pausas `SIGSTOP`/`SIGCONT`.

### Página Mods

A página **Mods** lê automaticamente as subpastas de `%USERPROFILE%\Downloads\NiceStudio\Mods` que contenham um arquivo `mod.ini`. Cada pasta pode oferecer:
- `Name`, `Description`, `Preview`, `PluginFile`, `InstallFile` e `Source` no manifesto;
- uma imagem ou GIF local para o cartão;
- um arquivo de plugin `.lua` que será copiado para a pasta local do Roblox Studio.

**Baixar Mod** copia somente o arquivo declarado para `%LOCALAPPDATA%\Roblox\Plugins\`. **Desinstalar** remove somente esse arquivo gerenciado. Depois de instalar/remover, reinicie o Roblox Studio para carregar ou descarregar o plugin. Use **Atualizar lista** depois de adicionar ou remover uma pasta de mod.

Mods preparados nesta versão:
- **GIFs Aleatórios** — o NiceStudio reproduz os GIFs locais da pasta `Mods\GIF Aleatório\gifs` em um player nativo, redimensionável e arrastável, dentro da área cliente do Studio. O arquivo `RandomGifs.plugin.lua` também é um protótipo legado; o player atual não depende de plugin Roblox nem de IDs de AnimatedImage.

**Preparar a playlist:** coloque arquivos `.gif` em `Mods\GIF Aleatório\gifs` antes de instalar o mod. Eles serão copiados para o runtime local e reproduzidos em sequência aleatória, sem repetir o mesmo GIF consecutivamente quando houver mais de um. Também é possível adicionar GIFs diretamente em `%LOCALAPPDATA%\NiceStudio\ModsRuntime\Gif\gifs`; o player atualiza a playlist quando a animação termina. Não é necessário importar, publicar ou obter IDs de AnimatedImage, nem fornecer senha, cookie ou token da conta Roblox.

O player externo de GIF é executado pelo NiceStudio como janela-filha do Roblox Studio. Ele permanece dentro dos limites da área cliente, funciona com a janela maximizada ou restaurada e é ocultado/encerrado junto com a sessão do Studio.

- **Visual Vidro** - amplia o viewport 3D nativo do Roblox Studio por baixo dos painéis laterais e inferiores translúcidos. O mapa visto através do vidro é renderizado pela própria cena 3D, sem captura espelhada ou um segundo player com FPS independente. O viewport central e a interface/GUI do jogador permanecem sem opacidade global. Use **Configurar Mod** para ajustar a opacidade (30–100) e o desfoque dentro do NiceStudio; as alterações são aplicadas ao Studio aberto. Remover o mod restaura os tamanhos e estilos originais dos painéis.

Outros botões:

- **Salvar tema… / Abrir tema…** — salva/carrega sua combinação (preset + destaque + ajustes individuais + esquema e ajustes das cores dos scripts) em arquivo `.json`.
- **Restaurar padrão do Studio** — volta o executável ao original (hash conferido) e remove os arquivos de tema.
- **Abrir pasta de temas** — abre `%APPDATA%\StudioChroma\themes`, onde ficam os temas salvos.
- **Abrir Studio** — abre o Roblox Studio desta versão.

Também é possível abrir um tema JSON exportado do próprio Roblox: o StudioChroma calcula a diferença para o tema original e importa só os ajustes.

### Presets e esquemas de cores dos scripts

O pacote de temas do Windows mantém 12 presets de interface (6 escuros e 6 claros) e o Foundation traz as cores do editor de scripts em `Presets/RobloxDefault`, `Extra1`, `Extra2` e `Custom` (49 tokens: `Default`, `Keyword`, `String`, `Number`, `Comment`, `Function`, `Builtin`, `Property`, `Method`, `Type`, `Background`, `SelectionBackground`, `ActiveLine` etc.).

- **Cores dos scripts:** Roblox Padrão, Monokai, Dracula, One Dark, Nord, Tokio Night, Solarized Escuro, Solarized Claro, Gruvbox, GitHub Light, Catppuccin Mocha e VS Code Dark.
- O esquema escolhido é replicado nos quatro presets internos e pode ser refinado cor por cor (as alterações são salvas em `ScriptOverrides` no perfil e nos arquivos de tema).
- A interface de presets de tema base, cor de destaque, chips de estado e opacidade continua no código do tema, mas fica oculta: a página agora edita somente as cores do editor de scripts.

## Verificação do ambiente

Use o botão **Verificar ambiente** na barra inferior para conferir:

- Compilador C# Roslyn do Visual Studio Build Tools (opcional; necessário somente para recompilar o projeto).
- .NET Framework 4.8 ou superior.
- Instalação válida do Roblox Studio e sua versão executável mais recente.
- Estado aberto/fechado do Roblox Studio.
- Biblioteca nativa `libzstd` e temas originais de reserva incorporados ao aplicativo.

O NiceStudio pode instalar automaticamente o .NET Framework 4.8 e o Roblox Studio quando esses requisitos estiverem ausentes. Se o download falhar ou a instalação for cancelada, o relatório informa o que precisa ser corrigido.

## Como funciona

Nesta versão do Studio, os temas escuro/claro ficam embutidos (compactados) dentro do `RobloxStudioBeta.exe`, nos arquivos `FoundationDarkTheme.json` / `FoundationLightTheme.json`. O NiceStudio usa o instalador oficial do Microsoft .NET Framework 4.8 Runtime e o instalador oficial de Windows do Roblox Studio quando algum desses requisitos estiver ausente.

O StudioChroma:

1. Extrai os temas originais do executável e guarda um cache em `%LOCALAPPDATA%\StudioChroma\stock\<versão>\` (com cópia embutida no próprio app como reserva).
2. Gera uma versão editada do tema (só muda os códigos de cor hex; a estrutura e a ordem das chaves e a seção `Paths` ficam intactas, valores inválidos do original são preservados).
3. Com o Studio fechado, altera **10 bytes** no executável — o caminho embutido `:/Platform/...` vira `C:/Platfor/...` — fazendo o Studio carregar os temas de `C:\Platfor\Base\QtUI\themes\`.
4. Escreve os temas editados nessa pasta e guarda no `state.json` os hashes SHA-256 (antes/depois) para restaurar com segurança.

Além dos temas Qt, o NiceStudio também personaliza os módulos internos do Ribbon, Explorer, barra de dispositivos, Toolbox, Terrain Editor, Asset Manager e notificações. Para a Toolbox moderna, ele consulta `ExtraContent/LuaPackages/Packages/_Index/Foundation/lock.toml`, identifica a versão exata de `RbxDesignFoundations` usada pelo pacote Foundation e mapeia os tokens semânticos de `Default/Colors.lua` (paletas escura e clara). O original é salvo em `%LOCALAPPDATA%\StudioChroma\backup\<versão>\Colors.lua` e seu hash fica no `state.json`, portanto o mesmo mecanismo de restauração protege esse arquivo. O patch altera chamadas nomeadas `Color3.fromRGB` dentro das fábricas `createDark` e `createLight`; não faz substituição global em miniaturas de assets nem em imagens fornecidas pelo usuário. A Toolbox precisa ser recarregada após aplicar o tema.

Se o Roblox atualizar o Studio (nova pasta `version-*`), o patch antigo não vale mais: o app detecta a nova versão e você reaplica o tema com um clique (ele restaura o executável antigo antes de aplicar na nova versão).

## Integração Linux / Vinegar

A interface principal do Windows continua em C# WinForms; o aplicativo Linux tem interface e núcleo próprios em Rust. A edição nativa Linux agora acompanha a identidade visual do Windows — paleta, cartões, cabeçalho, abas e atalhos da tela inicial — mantendo as operações específicas de Wine/Vinegar. Isso não significa paridade funcional completa: recursos exclusivos do Windows, como Mods e personalização avançada do layout do Ribbon, não são simulados no Linux. Para usar os mesmos presets no Roblox Studio iniciado pelo Vinegar, escolha os temas no NiceStudio Windows e clique em **Exportar para Linux / Vinegar**. O ZIP exportado contém somente os temas Foundation escuro/claro, metadados e cores do editor de scripts. Baixe o aplicativo Linux na página [Releases](https://github.com/LuizinFT/NiceStudio/releases).

**Executável Windows no Linux (modo Wine experimental):** o pacote Linux também traz `Windows/NiceStudio.exe` e o script `NiceStudio-Windows-Wine.sh`, que tenta executar a interface Windows pelo Wine usando o prefixo do Vinegar. Requer Wine e Wine Mono/.NET compatível já configurados nesse prefixo. Não instala dependências nem promete compatibilidade completa; a versão Linux nativa em Rust continua recomendada.

No Linux:
1. Baixe e extraia o pacote `NiceStudio-Linux-x86_64` da página Releases.
2. Execute `./NiceStudio`. Se necessário, use `chmod +x NiceStudio NiceStudio-Linux.sh NiceStudio-Windows-Wine.sh install-desktop.sh`. Para experimentar a interface Windows no Wine, execute `./NiceStudio-Windows-Wine.sh`. Para criar um atalho, execute `./install-desktop.sh`; ele grava um `.desktop` com o caminho absoluto. O instalador é POSIX shell e não requer Python.
3. O utilitário detecta o prefixo padrão do Vinegar Flatpak em `~/.var/app/org.vinegarhq.Vinegar/data/vinegar/prefixes/studio` (além de `~/.local/share/vinegar` e `$XDG_DATA_HOME/vinegar`). Se necessário, escolha manualmente a pasta `prefixes/studio`.
4. Para iniciar o Studio, o utilitário procura o Vinegar de várias formas: Flatpak (`flatpak run org.vinegarhq.Vinegar studio run`), comando `vinegar` no `PATH` (ou em `~/.local/bin`, `~/bin`, `~/.cargo/bin`) e um **comando personalizado** salvo na configuração (`~/.config/nicestudio-vinegar/config.json`, campo `VinegarCommand`, ou `--vinegar-command`). Se um formato falhar, os demais são testados e a mensagem final mostra o erro de cada tentativa — resolvendo o caso em que o NiceStudio não abria o executável do Vinegar.
5. Selecione o pacote ZIP, clique em **Aplicar tema e cores dos scripts** e use **Abrir Roblox Studio pelo Vinegar** para iniciar.
6. Para desfazer, feche o Studio e clique em **Restaurar backup**.

Recursos adicionais do utilitário Linux:
- **Cores dos scripts:** o ZIP já contém os temas finais com o esquema e os ajustes de cores do editor de scripts; o `metadata.json` registra `ScriptScheme`, `ScriptOverrides`, `FontFamily` e `FontStyle`.
- **Limite de CPU (experimental):** fica desativado por padrão. Quando ativado, usa pausas curtas SIGSTOP/SIGCONT; pode causar interrupções e exige manter a janela NiceStudio aberta. O limite de CPU está disponível na GUI e em `--cpu-cap --cpu-limit N` (Ctrl+C encerra).
- **Fontes:** na aba **Fontes**, escolha um arquivo `.ttf`/`.otf` (por exemplo, uma cópia de `times.ttf`), o utilitário detecta o nome da família pelo próprio arquivo, substitui os arquivos `BuilderSans-*`, `BuilderMono-*`, `BuilderExtended-*` e `FiraMono-*` de `StudioFonts/` e `content/fonts/` da versão do Studio e atualiza os `QFont` do `GlobalSettings_13.xml` dos usuários do prefixo. **Restaurar fontes originais** recupera o backup guardado em `~/.local/state/nicestudio-vinegar/<hash>/<versão>/fonts-backup/`.
- **Linha de comando:** `--apply --package arquivo.zip`, `--restore`, `--launch`, `--detect-vinegar`, `--diagnostics`, `--vinegar-command "…"`, `--cpu-cap --cpu-limit N`, `--font arquivo.ttf --font-family "Nome"`, `--restore-fonts`, `--gui`.

O utilitário verifica se o Studio está fechado, exige exatamente dois marcadores de tema no executável e guarda o hash SHA-256 e cópias dos arquivos de tema anteriores. Se a versão do Studio mudar ou o executável deixar de corresponder ao backup, a restauração é recusada para evitar sobrescrever uma atualização. O estado de restauração fica em `~/.local/state/nicestudio-vinegar/` (ou em `$XDG_STATE_HOME`, quando definida).

**Escopo atual no Linux:** a aplicação Rust aplica temas Foundation e cores do editor de scripts, gerencia as fontes suportadas, inicia o Studio pelo Vinegar e oferece um limitador de CPU experimental. Não modifica módulos internos `.rbxm`, não desativa verificações de integridade e não altera automaticamente Wine, DXVK, Vulkan ou drivers gráficos. O binário Linux é distribuído em pacote próprio e não inclui arquivos Python.

## Limitações (comportamento real observado nesta versão do Studio)

- **Seguem o tema:** painéis Explorer, Properties e Saída (Output), abas de documento, menus/diálogos (Qt) e, após o patch dos plugins internos, Ribbon, Toolbox, Terrain Editor, Asset Manager e notificações.
- Alguns elementos internos ainda podem manter cores próprias quando usam valores fixos fora da paleta reconhecida pelo NiceStudio; a compatibilidade é conferida por versão dos módulos.
- A **base Escuro/Claro** do tema é decidida pelo próprio Studio (configurações do Studio). O seletor de preset de interface foi substituído pelo personalizador de cores do editor de scripts; feche o Studio, escolha as cores dos scripts e clique em **Aplicar tema** antes de reabri-lo.
- O limitador Linux de CPU é experimental, usa pausas SIGSTOP/SIGCONT e fica desativado por padrão; pode causar interrupções. Mantenha o NiceStudio aberto enquanto estiver ativo. No Windows, o monitor separado é mantido pelo HKCU Run (`NiceStudio --mods-watch`).
- A troca de fonte substitui os arquivos de fonte do Studio (Builder/Fira) e as preferências `QFont`; faça com o Studio fechado e use **Restaurar fontes originais** para voltar ao padrão. Fontes `.ttc` (coleções) não são usadas.
- Se o Roblox Studio atualizar para uma nova versão, reaplique o tema e a fonte: o backup de fontes é feito por versão do Studio.
- No editor 3D (viewport), as cores do cenário/projeto não são afetadas — só a interface do programa.
- **Vinegar/Linux:** a interface principal Windows permanece em C# WinForms, enquanto o aplicativo Linux é uma implementação nativa separada em Rust. Ele oferece temas, fontes, inicialização pelo Vinegar, diagnóstico de compatibilidade e um limitador de CPU experimental. O pacote Linux não exige Python/Tkinter e não modifica plugins internos `.rbxm`.

## Restaurar o original

Botão **Restaurar padrão do Studio** (com o Studio fechado). O app devolve os 10 bytes originais ao executável, confere o SHA-256 contra o hash guardado antes do patch, apaga `C:\Platfor` e limpa o estado. Se algo não conferir, ele avisa em vez de forçar.

## Avisos e riscos

- O executável do Studio fica **modificado** enquanto o tema está ativo. É reversível pelo botão de restaurar, mas:
- Antivírus/Defender pode sinalizar o `StudioChroma.exe` (programa não assinado que modifica outro programa). Se confiar, libere o arquivo.
- Modificar executáveis de terceiros pode conflitar com atualizações futuras do Studio — por isso o fluxo de reaplicar após atualizar existe. Use por sua conta e risco; não é um produto oficial da Roblox.
- **Sempre feche o Studio** antes de aplicar/restaurar. O app recusa continuar se o Studio estiver aberto.
- O app guarda backups/hashes das suas alterações em `%LOCALAPPDATA%\StudioChroma\state.json`.

## Onde ficam os dados

| Arquivo/pasta | Para quê |
|---|---|
| `%LOCALAPPDATA%\StudioChroma\state.json` | Hashes e offsets do patch aplicado |
| `%LOCALAPPDATA%\StudioChroma\profile.json` | Seu esquema/ajustes de cores dos scripts (compartilhados entre escuro/claro) e fonte/estilo escolhidos |
| `%LOCALAPPDATA%\StudioChroma\fonts-backup\<versão>\` | Cópias originais dos arquivos de fonte do Studio e do `GlobalSettings_13.xml` |
| `%LOCALAPPDATA%\StudioChroma\stock\<versão>\` | Cache dos temas originais extraídos do exe |
| `%APPDATA%\StudioChroma\themes\` | Temas salvos por você (Salvar tema…) |
| `C:\Platfor\Base\QtUI\themes\` | Temas ativos que o Studio carrega (só existe com tema aplicado) |

## Compilar a partir do código

Requer o compilador Roslyn do Visual Studio (`csc.exe`) em:

```
C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe
```

Feche o StudioChroma antes (senão o exe fica travado) e rode:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

Os temas originais atuais em `fallback\` são embutidos no exe como reserva caso a extração do executável do Studio falhe.

## Capturas de tela

Ver pasta `screenshots\`: antes/depois no Studio (Roxo Meia-noite e Dracula) e a tela do app.


## Player GIF externo do Windows

A aba Mods reconhece o manifesto Type=ExternalApp e RuntimeMode=gif. O NiceStudio executa o player GIF em uma janela-filha do Roblox Studio. O monitor de fundo observa as sessões RobloxStudioBeta.exe, inicia o player quando a janela principal está disponível e encerra o processo quando o Studio fecha ou o player é desinstalado.

- **GIFs Aleatórios:** reproduz arquivos locais em uma janela redimensionável, com limite máximo de 200 × 200 px.
- Os arquivos da playlist ficam em %LOCALAPPDATA%\NiceStudio\ModsRuntime\Gif\gifs; novos GIFs adicionados nessa pasta entram na rotação quando a animação atual termina.
- O monitor é iniciado junto com o Windows via HKCU Run. A mesma instância --mods-watch aplica o teto de 20% de CPU ao Roblox Studio, mesmo sem o player instalado; o mutex Local\NiceStudio.ModWatcher evita instâncias duplicadas.
- A execução não requer importação como AnimatedImage, beta feature ou upload para a conta Roblox.

### Player GIF: sequência e temporização nativa

O player usa FrameDimension.Time e PropertyTagFrameDelay (0x5100) para ler todos os quadros e o atraso de cada quadro do arquivo. Não há limitador fixo de 30/60 FPS: o temporizador respeita o atraso individual informado pelo GIF (unidades de 1/100 s). A reprodução pausa quando o Studio é minimizado e retoma quando a janela é restaurada.

### Encerramento do player na saída do Roblox Studio

- O monitor inicia o player depois que RobloxStudioBeta.exe apresenta um MainWindowHandle válido.
- O player encerra quando o processo do Studio termina ou quando o marcador de instalação é removido.
- O monitor verifica as sessões a cada 500 ms; o overlay verifica o estado da janela e do processo a cada 250 ms.

### Player confinado à janela do Roblox Studio

- O player é uma janela-filha Win32 do HWND principal do Roblox Studio via SetParent e estilo WS_CHILD; o Windows recorta automaticamente qualquer parte que ultrapassaria a área cliente.
- O monitor acompanha o PID da sessão, tanto maximizada quanto restaurada. Ao minimizar, o player fica oculto; ao restaurar, reaparece.
- O player começa no canto superior direito da área cliente, pode ser arrastado/redimensionado e permanece dentro dos limites do Studio.
- A playlist é relida no fim de cada animação; quando há mais de um arquivo, o player evita repetir o mesmo GIF consecutivamente.
