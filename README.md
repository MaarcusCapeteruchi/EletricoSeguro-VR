# ⚡ EletricoSeguro VR

**Treinamento imersivo de segurança elétrica em Realidade Virtual**, desenvolvido em Unity como projeto acadêmico no **UNISAGRADO (Jaú/SP)**.

O app simula, em ambiente VR, situações reais de segurança elétrica baseadas na **NR-10**, permitindo praticar procedimentos sem risco. Esta versão inclui **simuladores jogáveis no Editor (Play mode, desktop)** para demonstração — sem necessidade de óculos VR.

---

## 🎯 Objetivo

Ensinar, de forma prática e interativa:
- O uso correto de **EPIs** (Equipamentos de Proteção Individual) conforme a NR-10;
- O **procedimento seguro de desenergização** em instalações elétricas;
- Os fundamentos de **resistores** (código de cores, medição e circuitos).

---

## 🕹️ Cenários

### 1. NR-10 / EPI
Identifique → verifique → equipe cada EPI mirando nos objetos da bancada. Ao equipar, as **zonas do corpo acendem** (capacete→cabeça, luvas→mãos, etc.) e o **checklist pré-trabalho** é preenchido.

### 2. Instalação Elétrica
Siga a **sequência de segurança obrigatória**: desligar o disjuntor → verificar ausência de tensão → instalar os condutores e a tomada → conectar os terminais → religar e testar. Pular etapas é **penalizado** (aviso de PERIGO!). Ao concluir com segurança, o **circuito energiza** (a lâmpada acende).

### 3. Resistores
Cena **informativa**: painéis com a **tabela de código de cores** e as **fórmulas** (série, paralelo, misto), além dos exemplos de circuito. Explore a sala livremente.

### 🏠 Menu principal
Mire em um dos cards de cenário por ~1 segundo para **entrar** no respectivo treinamento.

---

## ▶️ Como rodar

1. Abra o projeto no **Unity 2022.3 LTS**.
2. Abra a cena **`Assets/Scenes/EletricoSeguro/MainMenu.unity`**.
3. Aperte **▶ Play** e clique uma vez na janela **Game** (captura o mouse).
4. Use os controles abaixo. Você também pode abrir e jogar cada cenário diretamente pela pasta `Assets/Scenes/EletricoSeguro/`.

### Controles (Play mode / desktop)
| Ação | Tecla |
|------|-------|
| Andar | **W A S D** |
| Correr | **Shift** |
| Olhar | **Mouse** |
| Interagir | **Mirar** (centralizar o `+`) num objeto por ~1s |
| Liberar o mouse | **ESC** |

---

## 🧱 Estrutura do projeto

```
Assets/
├── Scenes/EletricoSeguro/   # MainMenu, NR10_EPI, InstalacaoEletrica, Resistores
├── Scripts/                 # Lógica dos cenários, runners de demo, UI, VR
├── Editor/                  # Ferramentas (criar cenas, trocar modelos, preparar demos)
├── Models/                  # Modelos 3D (.glb / .fbx) dos EPIs, ferramentas, etc.
└── ...
CodigoFonte_EletricoSeguro.txt   # Todos os scripts C# reunidos em um arquivo
```

---

## 🛠️ Tecnologias

- **Unity 2022.3 LTS**
- **XR Interaction Toolkit** · **OpenXR**
- **Input System** (novo)
- **glTFast** (importação de modelos `.glb`)
- **TextMeshPro**
- Alvo de build: **Android** (Google Cardboard / VR Box)

---

## 👥 Autores

- **Marcus Vinicius**
- **Cesar Otavio**

Projeto acadêmico — **UNISAGRADO**, Jaú/SP.
