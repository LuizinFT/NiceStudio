# NiceStudio 2026.12.23 (versão 1.2.3)

## Seleção de paletas — Script e Layout

- Os dois controles de paletas agora usam seleção exclusiva de um único item.
- A mudança de seleção invalida a lista inteira para redesenhar o item anterior e o novo item, removendo bordas azuis antigas que ficavam presas na tela.
- As listas também são invalidadas ao terminar de reconstruir os itens.
- A seleção visual continua separada da ação de aplicar o tema ao Roblox Studio.

## Aba Fontes

- Remove a frase auxiliar abaixo do controle de tamanho da fonte.
- Mantém apenas família e estilo selecionados em uma única linha compacta, usando reticências se o texto for longo.
- Reduz a altura reservada para a informação da fonte.

## Compatibilidade mantida

- Mantém a compatibilidade com RbxDesignFoundations 6.4.0 da versão 1.2.2.
- Preserva os backups e a validação de integridade dos arquivos do Roblox Studio.
- Mantém a versão Linux nativa em Rust e sua integração com Wine/Vinegar.

## Verificações

- Build Windows e verificação automática dos dois controles de seleção e da área compacta de fontes.
- Build, testes Rust e smoke test gráfico Linux existentes.

## Downloads

- `NiceStudio-Windows-x64.zip`
- `NiceStudio-Linux-x86_64.zip`
- `NiceStudio-Linux-x86_64.tar.gz`
- Arquivos `SHA256SUMS-*.txt`

O NiceStudio é um projeto independente e não é um produto oficial da Roblox.
