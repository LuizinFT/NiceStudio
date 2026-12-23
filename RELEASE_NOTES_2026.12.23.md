# NiceStudio 2026.12.23 (versão 1.2.1)

## Publicação de distribuição corrigida (r1)
- Nova release separada, com pacotes Windows e Linux e seus manifests SHA-256.
- Corrige a permissão de execução do launcher Wine no Linux (modo Git 100755).
- O pacote Linux inclui o executável Windows original, sua configuração e a pasta Mods.
- Todos os downloads são reconstruídos e publicados pelos workflows desta release.

## Windows x64
- Corrige o texto de status cortado na aba **Fontes**: mensagem mais curta, com quebra de linha e área de status ampliada.
- O executável inclui metadados de versão 1.2.1.
- Mantém os mods distribuídos e o utilitário de configuração de links.

## Linux x86_64
- Launcher nativo em Rust, versão 1.2.1.
- Sem dependência de Python ou Tkinter.
- Integração com Wine/Vinegar, temas Foundation e cores de script.
- Interface Rust redesenhada para acompanhar a identidade visual Windows: paleta, cabeçalho, cartões arredondados, abas, atalhos iniciais e barra de status.
- Backups, hashes, validação de caminhos e restauração transacional.
- Descoberta de fontes japonesas via Fontconfig.
- CI validou testes Rust, check musl, dependências ELF, CLI, instalador de atalhos e abertura real da interface em Xvfb.

## Compatibilidade Windows no Linux (experimental)
- O pacote Linux agora inclui o executável WinForms `Windows/NiceStudio.exe` e um launcher para executá-lo pelo Wine.
- O launcher tenta usar o prefixo do Vinegar, preserva pastas Mods já existentes e não instala nem altera runtimes do Wine.
- A interface Rust continua sendo a opção Linux nativa recomendada; a variante Wine depende da compatibilidade WinForms/Win32 do ambiente.

## Downloads
- `NiceStudio-Windows-x64.zip`
- `NiceStudio-Linux-x86_64.zip`
- `NiceStudio-Linux-x86_64.tar.gz`
- Arquivos `SHA256SUMS-*.txt`

O NiceStudio é um projeto independente e não é um produto oficial da Roblox.