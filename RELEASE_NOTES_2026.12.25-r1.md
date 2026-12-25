# NiceStudio 2026.12.25 — versão 1.2.6

## Seleção exclusiva das paletas

- Restaura a seleção de apenas um item por vez nas listas de paletas das abas Cores Script e Cores Layout.
- Atualiza o desenho da lista sempre que a seleção muda, redesenhando o item anterior e o novo para evitar realces antigos presos na interface.
- Atualiza também as listas após reconstruir os itens, mantendo o destaque visual sincronizado com o item selecionado.
- A seleção visual continua separada da ação de aplicar o tema ao Roblox Studio.

## Interface localizada

- Mantém a tradução das páginas Cores Script, Cores Layout, Mods, Fontes e Idiomas, incluindo rótulos, botões, menus, tooltips e controles dinâmicos.
- Mantém a troca de idioma da interface sem reiniciar o NiceStudio.

## Distribuições e verificações

- Windows x64 e Linux x86_64 atualizados para a versão 1.2.6.
- O fluxo Windows valida a seleção exclusiva nas duas listas de paletas antes de empacotar o aplicativo.
- O fluxo Linux reconstrói e testa o binário Rust nativo, incluindo testes unitários, dependências, atalhos e abertura gráfica sob Xvfb.
- Os pacotes e checksums SHA-256 serão publicados na release v2026.12.25-r1.

O NiceStudio é um projeto independente e não é um produto oficial da Roblox.
