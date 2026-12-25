# NiceStudio 2026.12.25 — versão 1.2.8

## Visual Vidro (Windows)

- Substitui a imagem de fundo espelhada por uma ampliação do viewport 3D nativo do Roblox Studio por baixo dos painéis laterais e inferiores.
- O mapa que aparece através da transparência é renderizado pela mesma cena 3D do Studio, em vez de uma captura/segunda janela com cadência de quadros separada.
- A transparência e o desfoque são aplicados somente ao fundo DWM dos painéis; os textos, ícones e controles permanecem opacos. O viewport central e a interface/GUI do jogador não recebem opacidade global.
- Mantém a configuração de opacidade e desfoque em `Mods/Vidro Studio/vidro.ini`.
- Adiciona a janela interna **Configurar Mod** no NiceStudio, com controle de opacidade (30–100) e opção de desfoque.
- Inclui também o painel Output inferior na detecção do layout.
- Corrige a restauração do layout ao remover o mod: o marcador desativa o auxiliar primeiro, e o Studio é devolvido às dimensões e estilos salvos.
- Evita reaplicar o estilo de transparência em cada atualização da interface; a configuração só é atualizada quando muda.

## Windows e Linux

- Alinha as versões do executável Windows e do pacote Rust Linux em `1.2.8`.
- Mantém os recursos recentes do catálogo de cores de scripts da versão `1.2.7`.
- A pipeline Linux continua executando testes Rust, compilação nativa Linux, verificação do pacote extraído e smoke test da GUI sob Xvfb antes de anexar o pacote à release.

## Verificação

- Compilação C# Windows da árvore atual do repositório: aprovada.
- Inicialização do executável Windows de teste: aprovada.
- A aplicação do viewport em tempo real precisa ser confirmada com uma sessão do Roblox Studio aberta; não havia uma sessão ativa do Studio durante esta compilação.
- O build/teste Linux nativo será validado pela pipeline GitHub Actions da release, pois esta máquina Windows não tem WSL/Linux instalado.
