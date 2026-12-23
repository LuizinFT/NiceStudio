NiceStudio — Linux / Vinegar
Versão do aplicativo Linux: 1.2.1 (Rust)

APLICATIVO NATIVO
- A interface e o núcleo Linux são compilados em Rust.
- O pacote de execução não requer Python, Tkinter ou instalação de módulos Python.
- A interface funciona em sessões X11, XWayland e Wayland.
- Seletores de arquivos usam XDG Desktop Portal quando disponível, com fallback compatível do rfd.
- As configurações ficam em `~/.config/nicestudio-vinegar/config.json`; o estado e os backups ficam em `~/.local/state/nicestudio-vinegar/`.

MODO DE COMPATIBILIDADE COM O EXECUTÁVEL WINDOWS (EXPERIMENTAL)
- O pacote Linux também inclui o executável original `Windows/NiceStudio.exe` e seu `.config`.
- Para abrir a interface Windows dentro do Wine, execute `./NiceStudio-Windows-Wine.sh`.
- O launcher prioriza `NICESTUDIO_WINEPREFIX`, depois `VINEGAR_WINEPREFIX`/`WINEPREFIX`, e tenta detectar o prefixo Flatpak do Vinegar.
- É necessário ter Wine instalado no Linux e Wine Mono ou .NET Framework compatível no prefixo selecionado. O launcher não instala runtimes nem executa winetricks; a primeira execução pode inicializar/atualizar o prefixo conforme o comportamento do próprio Wine.
- Para escolher outro prefixo: `NICESTUDIO_WINEPREFIX="/caminho/do/prefixo" ./NiceStudio-Windows-Wine.sh`.
- Os mods incluídos são copiados para `Downloads/NiceStudio/Mods` no perfil Wine somente quando essa pasta ainda não existe. Pastas já existentes nunca são sobrescritas.
- Esta modalidade depende da compatibilidade WinForms/Win32 do Wine e é experimental; não há garantia de funcionamento idêntico em todas as distribuições ou versões. Para uso Linux nativo, prefira `./NiceStudio` (Rust).

REQUISITOS
- Linux x86_64.
- Ambiente gráfico X11/XWayland ou Wayland.
- Driver gráfico funcional e OpenGL disponível.
- Uma sessão D-Bus de usuário e `libdbus` para diálogos pelo XDG Desktop Portal.
- Um backend de portal GTK/GNOME ou KDE. O RFD usa o diálogo correspondente ao ambiente gráfico; o backend wlroots-only não implementa a API D-Bus exigida.
- Instale também `zenity`: ele é usado como fallback quando o portal falha e para alguns diálogos de mensagem.
- Para exibir japonês, instale uma fonte CJK, como Noto Sans CJK JP ou IPA Gothic.

ROBLOX STUDIO E VINEGAR
O NiceStudio não substitui nem configura automaticamente Wine, DXVK, Vulkan ou drivers gráficos. Para instalar o Vinegar, prefira o pacote oficial verificado do Flathub:
  flatpak install flathub org.vinegarhq.Vinegar

Requisitos publicados pelo Vinegar para Roblox Studio:
- Mínimo: CPU x86_64, 3 GB de RAM e OpenGL 4.4.
- Recomendado: kernel Linux 6.14 ou superior com NTSync, 8 GB de RAM e Vulkan 1.4.
A configuração do renderizador deve permanecer sob controle do Vinegar. Em GPUs compatíveis com Vulkan 1.4, a documentação do Vinegar recomenda DXVK; GPUs antigas podem exigir DXVK Legacy ou WineD3D, com desempenho variável.

INSTALAÇÃO
1. Extraia o pacote inteiro para uma pasta.
2. Se necessário, execute:
   chmod +x NiceStudio NiceStudio-Linux.sh install-desktop.sh
3. Abra com:
   ./NiceStudio
   ou
   ./NiceStudio-Linux.sh
4. Para criar um atalho no menu de aplicativos, execute:
   ./install-desktop.sh

O instalador do atalho é shell POSIX e não chama Python. Ele grava o atalho em `$XDG_DATA_HOME/applications` ou `~/.local/share/applications`.

DIAGNÓSTICO
- `./NiceStudio --help`
- `./NiceStudio --version`
- `./NiceStudio --detect-vinegar`
- `./NiceStudio --diagnostics`

O diagnóstico é somente leitura. Ele verifica arquitetura, kernel, sessão gráfica, Portals, Vulkan/OpenGL quando as ferramentas estão instaladas, Vinegar, prefixo e executável do Studio. Não instala pacotes nem altera configurações do sistema.

RECURSOS
- Aplicação/restauração dos temas Foundation escuro e claro e cores do editor de scripts.
- Backup SHA-256, validação de marcadores e restauração protegida do executável.
- Aplicação/restauração de fontes TTF/OTF com validação de manifesto e hashes. Se o backup foi criado por uma versão Python anterior e ainda não contém os novos hashes, reaplique a mesma fonte uma vez para migrar o manifesto sem substituir a cópia original; depois restaure normalmente.
- Inicialização do Roblox Studio pelo Vinegar (Flatpak ou comando personalizado).
- Monitor de CPU opcional e experimental; fica desativado por padrão porque utiliza pausas curtas SIGSTOP/SIGCONT e pode causar interrupções. Mantenha o NiceStudio aberto enquanto estiver ativo.

SEGURANÇA E LIMITES
- Feche o Roblox Studio antes de aplicar temas ou fontes.
- O NiceStudio cancela a operação se a versão, o tamanho, os marcadores ou os hashes do executável não corresponderem ao backup.
- Backups alterados ou apontando para fora da área de estado são rejeitados.
- O NiceStudio modifica apenas os arquivos Foundation e as fontes suportadas. Não altera módulos de plugins .rbxm nem desativa verificações de integridade.
- A interface Linux é nativa em Rust e mantém as operações próprias de Vinegar/Wine. A identidade visual foi alinhada à edição Windows: paleta azul-escura, cartões arredondados, cabeçalho, navegação por abas, atalhos iniciais e barra de status. Os recursos exclusivos do Windows (como Mods e personalização de layout do Ribbon) não são simulados na versão Linux.

COMPILAÇÃO A PARTIR DO CÓDIGO
Em Ubuntu 22.04 ou superior, instale as dependências de compilação:
  sudo apt-get install build-essential pkg-config libx11-dev libxkbcommon-dev libwayland-dev libegl1-mesa-dev libgl1-mesa-dev

Depois execute:
  ./build-linux.sh

O workflow Linux executa os testes Rust, compila o binário, abre a interface em Xvfb, valida o atalho de desktop e verifica as dependências ELF. O artefato de release é compilado em Ubuntu 22.04 para manter a base glibc o mais antiga possível dentro do ambiente atual de CI. Outras distribuições ainda devem ser verificadas pelo diagnóstico; nenhuma compatibilidade nativa em todas as distribuições é presumida.
