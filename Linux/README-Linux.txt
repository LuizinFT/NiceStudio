NiceStudio — Linux / Vinegar
Versão do launcher: 1.0.2

PACOTE VALIDADO
- O executável NiceStudio é compilado em um runner Ubuntu x86_64 pelo GitHub Actions.
- O binário incorpora o módulo Python nicestudio_vinegar.py e o extrai automaticamente para ~/.cache/nicestudio-vinegar/embedded/.
- O companion usa Python 3 do sistema. A interface gráfica requer Tkinter.
- O pipeline Linux verifica a sintaxe Python, executa os comandos de diagnóstico e testa a abertura real da janela com Xvfb antes de gerar o ZIP.

REQUISITOS
- Linux x86_64.
- Python 3.
- Tkinter para a interface gráfica (o launcher verifica e tenta instalar com autorização administrativa).
- Roblox Studio instalado em um prefixo Wine/Vinegar para aplicar temas ou iniciar o Studio.

COMO INICIAR
1. Extraia o ZIP inteiro para uma pasta. O pacote preserva a permissão de execução Linux dos iniciadores.
2. Para abrir pelo terminal, entre na pasta extraída e execute:
   ./NiceStudio
   ou ./NiceStudio-Linux.sh
3. Para abrir pela área de trabalho, use NiceStudio.desktop. Se o ambiente perguntar, escolha Permitir iniciar/Confiar. O atalho abre um terminal para mostrar mensagens de diagnóstico.
4. Se o gerenciador de arquivos remover a permissão de execução ao extrair, abra um terminal nessa pasta e execute:
   chmod +x NiceStudio NiceStudio-Linux.sh NiceStudio.desktop
5. Se o Tkinter estiver ausente, autorize a instalação solicitada pelo sistema. Se a distribuição não oferecer pkexec/sudo ou não for reconhecida, instale o pacote Tkinter da sua distribuição e tente novamente.

PACOTES TKINTER COMUNS
- Debian, Ubuntu e derivados: sudo apt-get install python3-tk
- Fedora e derivados: sudo dnf install python3-tkinter
- Arch e derivados: sudo pacman -S tk
- openSUSE: sudo zypper install python3-tk
- Alpine: sudo apk add py3-tkinter tcl tk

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
