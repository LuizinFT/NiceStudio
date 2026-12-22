NiceStudio — Linux / Vinegar

BINÁRIO
- NiceStudio: executável ELF 64-bit para Linux x86_64, compilado em Rust para x86_64-unknown-linux-musl.
- O binário incorpora o módulo Python nicestudio_vinegar.py e o extrai automaticamente para ~/.cache/nicestudio-vinegar/embedded/ quando é iniciado.
- O launcher usa Python 3 instalado no Linux como runtime. Ao abrir a interface, verifica o Tkinter e tenta instalá-lo com autorização do sistema caso esteja ausente.
- nicestudio_vinegar.py permanece nesta pasta como código-fonte e alternativa manual.

IDIOMAS
- A interface gráfica oferece Português e 日本語 (japonês).
- Selecione o idioma no canto superior direito da janela.
- A preferência fica salva em ~/.config/nicestudio-vinegar/config.json e é mantida nas próximas aberturas.
- Para exibir os caracteres japoneses corretamente, use uma fonte CJK instalada no ambiente Linux, caso a fonte padrão não tenha esses glifos.

REQUISITOS
- Linux x86_64.
- Python 3.
- Roblox Studio instalado em um prefixo Wine/Vinegar.
- Para a instalação automática do Tkinter, uma conta com permissão administrativa e um gerenciador de pacotes compatível.

COMO INICIAR
1. Extraia esta pasta no Linux.
2. Abra um terminal nesta pasta e dê permissão de execução:
   chmod +x NiceStudio NiceStudio-Linux.sh
3. Execute:
   ./NiceStudio
4. Se Tkinter estiver ausente, o NiceStudio tenta abrir a autenticação do sistema e instalar o pacote correto. Autorize a instalação para que a janela seja aberta.
5. Se a distribuição não tiver pkexec/sudo ou não for reconhecida, instale o Tkinter manualmente e execute ./NiceStudio novamente.

GERENCIADORES SUPORTADOS PARA A INSTALAÇÃO AUTOMÁTICA
- Debian, Ubuntu e derivados: apt-get / python3-tk
- Fedora e derivados: dnf / python3-tkinter
- Arch e derivados: pacman / tk
- openSUSE: zypper / python3-tk
- Alpine: apk / py3-tkinter

COMANDOS
- ./NiceStudio --help
- ./NiceStudio --detect-vinegar
- ./NiceStudio --cpu-cap --cpu-limit 20
- ./NiceStudio --apply --package caminho/do/pacote.zip

Os comandos de terminal não precisam do Tkinter. A interface tem as abas Tema e cores dos scripts, Iniciar Studio e CPU e Fontes. O utilitário aplica/restaura temas Foundation no prefixo Wine/Vinegar, gerencia fontes do Roblox Studio e pode limitar a CPU do Studio.

LIMITES
Este binário é o launcher e companion Linux do NiceStudio. A interface principal Windows, escrita em C# WinForms, ainda não foi portada integralmente para Linux. O companion Linux mantém as funções de tema, fontes, inicialização pelo Vinegar e limite de CPU. Python 3 continua sendo necessário; o Tkinter é verificado e instalado pelo launcher quando a distribuição oferece um gerenciador compatível e o usuário autoriza.
