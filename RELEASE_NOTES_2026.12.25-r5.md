# NiceStudio 2026.12.25 — correção do Visual Vidro (1.2.8-r5)

## Visual Vidro — Windows

- Restaura e preserva a expansão do viewport 3D nativo por trás dos painéis laterais e inferior; não é captura, espelhamento ou imagem duplicada.
- Aumenta a visibilidade do cenário através dos fundos que aceitam o material DWM: opacidade padrão 38%, desfoque desativado.
- Estende a aplicação de vidro às grandes superfícies Qt detectadas nos docks, quando aceitam o material do compositor.
- Corrige a conversão de coordenadas de janelas-filhas e valida a expansão depois de aplicar a geometria.
- Limita a duas tentativas por geometria real, em vez de reaplicar o redimensionamento continuamente.
- Aguarda quando o viewport está fora da área visível do monitor, evitando deslocar janelas Qt para coordenadas como 32000 durante minimização/ocultação.
- Mantém textos e controles sem opacidade global. Algumas superfícies internas do Explorer/Properties ainda podem permanecer escuras porque são pintadas opacamente pelo próprio Roblox Studio/Qt.

## Verificação

- Compilação Windows C# aprovada.
- Execução do auxiliar em uma sessão real do Roblox Studio confirmada.
- Log de teste: viewport expandido e verificado com Body=[0,147,1920,1020] e Viewport=[3,216,1917,1017] (1914×801 px), opacidade 38%, desfoque desativado.
- A geometria permaneceu estável durante a captura de verificação; sem ciclos sucessivos de resize.
- A release binária combinada não foi recriada apenas para Windows, para não deixar Windows e Linux em versões diferentes.
