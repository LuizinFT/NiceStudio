# NiceStudio 2026.12.23 (versão 1.2.2)

## Correção de compatibilidade — Roblox Studio / RbxDesignFoundations 6.4.0

- Atualiza o mapa de cores semânticas usado pelo patch de Layouts para a paleta efetiva de `RbxDesignFoundations 6.4.0`.
- Inclui os dez valores RGB escuros do pacote atual, além dos aliases de paleta anteriores.
- O patch continua limitado às chamadas `Color3.fromRGB` dentro de `createDark()` e `createLight()`; não altera imagens, miniaturas, assets de usuários ou transparências.
- A preparação dos plugins permanece transacional: os arquivos só são gravados depois que todos os alvos forem preparados e validados. Uma incompatibilidade não deixa Ribbon, Explorer, Toolbox ou outros módulos parcialmente modificados.
- A mensagem de incompatibilidade agora informa quantas cores foram analisadas, em vez de afirmar genericamente que o arquivo não contém tokens.
- Adiciona um teste de regressão para a paleta 6.4.0, executado no workflow Windows.

## Windows x64

- Executável e metadados atualizados para a versão 1.2.2.
- Mantém a correção do texto de status cortado na aba **Fontes**.
- O workflow compila o NiceStudio e executa o teste de compatibilidade Foundation antes de empacotar a distribuição.
- O pacote mantém os mods e o utilitário de configuração de links.

## Linux x86_64

- Launcher nativo em Rust atualizado para a versão 1.2.2.
- Mantém a interface alinhada à identidade visual Windows: paleta escura, cabeçalho, cartões arredondados, abas, atalhos iniciais e barra de status.
- Mantém integração com Wine/Vinegar, temas Foundation, cores de script, fontes e limite de CPU experimental.
- Sem dependência de Python ou Tkinter.

## Verificações automatizadas

- Teste de regressão com uma amostra da paleta Foundation 6.4.0.
- Teste read-only com o `Colors.lua` instalado, quando fornecido ao script de verificação.
- Testes Rust, checagem de formatação, portabilidade musl, compilação Linux GNU, validação ELF/CLI, scripts POSIX e smoke test gráfico sob Xvfb no workflow Linux.
- Compilação Windows e teste Foundation no workflow Windows.

## Downloads

- `NiceStudio-Windows-x64.zip`
- `NiceStudio-Linux-x86_64.zip`
- `NiceStudio-Linux-x86_64.tar.gz`
- Arquivos `SHA256SUMS-*.txt`

O NiceStudio é um projeto independente e não é um produto oficial da Roblox.
