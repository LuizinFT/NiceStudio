NiceStudio — Linux / Vinegar
Versão do launcher: 1.0.5

PACOTE VALIDADO
- O launcher Rust é compilado como binário estático x86_64-musl; ele não depende da glibc da distribuição.
- O binário incorpora o módulo Python nicestudio_vinegar.py e o extrai automaticamente para ~/.cache/nicestudio-vinegar/embedded/.
- O companion usa Python 3 do sistema. A interface gráfica requer Tkinter e as bibliotecas gráficas fornecidas pela distribuição.
- O pipeline Linux executa testes unitários Python e Rust, verifica o ELF estático, valida os scripts shell, abre a interface em Xvfb 800x600 e testa o atalho instalado a partir do ZIP extraído.

REQUISITOS
- Linux x86_64.
- Python 3.
- Tkinter para a interface gráfica (o launcher verifica e tenta instalar com autorização administrativa).
- Sessão gráfica X11 ou XWayland para a interface Tkinter.
- Roblox Studio instalado em um prefixo Wine/Vinegar para aplicar temas ou iniciar o Studio.

COMO INICIAR
1. Extraia o ZIP inteiro para uma pasta. O pacote preserva a permissão de execução dos arquivos Linux.
2. Para abrir diretamente, entre na pasta extraída e execute ./NiceStudio (ou ./NiceStudio-Linux.sh).
3. Para adicionar o NiceStudio ao menu de aplicativos, execute uma vez ./install-desktop.sh. O instalador cria um atalho com o caminho absoluto da pasta extraída; depois, abra NiceStudio pelo menu do sistema.
4. Se o gerenciador de arquivos remover as permissões ao extrair, execute na pasta do pacote:
   chmod +x NiceStudio NiceStudio-Linux.sh install-desktop.sh
   Depois, execute ./install-desktop.sh novamente.
5. Se o Tkinter estiver ausente, autorize a instalação solicitada pelo sistema. Se a distribuição não oferecer pkexec/sudo ou não for reconhecida, instale o pacote Tkinter da sua distribuição e tente novamente.

PACOTES TKINTER COMUNS
- Debian, Ubuntu e derivados: sudo apt-get install python3-tk
- Fedora e derivados: sudo dnf install python3-tkinter
- Arch e derivados: sudo pacman -S tk
- openSUSE: sudo zypper install python3-tk
- Alpine: sudo apk add python3-tkinter tcl tk

DISTRIBUIÇÕES
O launcher Rust é estático e não exige uma versão específica da glibc. O companion Python usa o Python 3 e as bibliotecas Tk/Tcl fornecidas pelo sistema; portanto, esses pacotes continuam sendo dependências da distribuição. O pacote e os testes são verificados no Ubuntu 24.04 e no Alpine Linux 3.22 (musl).

VINEGAR E SEGURANÇA
Para instalar o Vinegar, prefira o pacote oficial do Flathub:
  flatpak install flathub org.vinegarhq.Vinegar
Os pacotes nativos de algumas distribuições são mantidos pela comunidade e não têm garantia de segurança ou suporte dos mantenedores oficiais do Vinegar. O NiceStudio não baixa executáveis de terceiros nem substitui o Wine do Vinegar. Mantenha o Vinegar atualizado pelo Flathub.

DIAGNÓSTICO
- ./NiceStudio --help
- ./NiceStudio --detect-vinegar

Os comandos de diagnóstico não precisam do Tkinter. Para conferir o ambiente gráfico, abra ./NiceStudio sem argumentos.

IDIOMAS
- A interface gráfica oferece Português e 日本語 (japonês).
- Selecione o idioma no canto superior direito da janela.
- A preferência fica salva em ~/.config/nicestudio-vinegar/config.json.

LIMITES
Este binário é o launcher e companion Linux do NiceStudio. A interface principal Windows, escrita em C# WinForms, ainda não foi portada integralmente para Linux. O companion Linux oferece temas Foundation, cores dos scripts, gerenciamento de fontes, inicialização pelo Vinegar e limite de CPU do Studio.
