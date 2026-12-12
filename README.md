<p align="center">
  <img src="logo.png" alt="mamfo Clean" width="120" />
</p>

<h1 align="center">mamfo Clean</h1>

<p align="center">
  Limpeza de temporários dos browsers e do Windows.<br/>
  Feito pela <a href="https://mamfo.net">mamfo.net Software</a>.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/plataforma-Windows%2010%20%2F%2011-2E6BFF" alt="Windows 10/11" />
  <img src="https://img.shields.io/badge/idioma-PT%20%7C%20EN-FF6A00" alt="PT | EN" />
  <img src="https://img.shields.io/badge/licen%C3%A7a-MIT-green" alt="MIT" />
</p>

---

## O que faz

O **mamfo Clean** liberta espaço em disco removendo ficheiros temporários que
nenhum programa precisa de guardar — tudo a partir de uma só janela, com a
identidade visual do mamfo.net.

### Browsers

| Browser | O que limpa |
| --- | --- |
| Google Chrome | Cache, Code Cache, GPUCache, DawnCache, Shader Cache, Service Worker |
| Microsoft Edge | Idêntico ao Chrome |
| Mozilla Firefox | `cache2`, `offlinecache`, miniaturas, shader cache |
| Brave / Opera / Vivaldi | Idêntico ao Chrome |
| *Opcional:* Cookies e histórico | Fecha as sessões abertas — **os favoritos ficam intactos** |

Os browsers instalados são detetados automaticamente. Se um browser estiver
aberto, o item é sinalizado como `aberto` e é ignorado até o fechar.

### Windows

- Temporários do utilizador (`%TEMP%`)
- Temporários do Windows (`C:\Windows\Temp`)
- Cache do Windows Update (`SoftwareDistribution\Download`)
- Miniaturas e ícones do Explorador
- Cache da Internet
- Prefetch *(desmarcado por omissão)*
- Logs do Windows

Os itens que exigem privilégios de administrador estão assinalados com a
etiqueta `requer admin` e o botão **Reiniciar como administrador** eleva a
aplicação numa só clique.

### Lixeira

Consulta o tamanho real da lixeira e esvazia-a sem confirmações desnecessárias.

---

## Segurança

- Só remove o que está explicitamente definido no catálogo (`Services/TargetCatalog.cs`).
- Ficheiros em uso são **ignorados**, nunca forçados.
- Não seguem ligações simbólicas/junctions (evita apagar tudo por engano).
- Não toca em palavras-passe (`Login Data`) nem nos favoritos.
- O serviço do Windows Update é apenas parado durante a limpeza do seu cache e
  voltado a arrancar de seguida.

---

## Atualizações automáticas

A aplicação consulta a API pública do GitHub ao abrir:

```
GET https://api.github.com/repos/mamfo/win-mamfoclean/releases/latest
```

Se existir uma versão superior, aparece um aviso na janela com o botão
**Atualizar agora**. A atualização:

1. descarrega o instalador do release para `%LOCALAPPDATA%\mamfo\Clean\updates`;
2. corre-o em modo silencioso (`/SILENT`);
3. fecha a aplicação e volta a abri-la ao fim da instalação.

Também pode verificar manualmente pelo botão **Verificar atualizações** no rodapé.

### Publicar uma versão

```bash
git tag v1.1.0
git push origin v1.1.0
```

O workflow **Release** compila a aplicação, gera o instalador, calcula os
checksums SHA-256 e publica tudo num release público — de onde a aplicação
passa a atualizar-se.

---

## Compilar localmente

Pré-requisitos: [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0)
e [Inno Setup 6](https://jrsoftware.org/ishl/).

```powershell
# build + instalador
.\build.ps1

# com versão específica
.\build.ps1 -Version 1.2.3
```

O instalador fica em `installer\Output\MamfoClean-Setup-<versão>.exe`.

Estrutura do projeto:

```
win-mamfoclean/
├── src/MamfoClean/          aplicação WPF
│   ├── Models/              itens de limpeza
│   ├── Services/            deteção, análise, limpeza, atualizações
│   ├── ViewModels/          lógica da janela
│   ├── Views/               logotipo em vetor
│   ├── i18n/                textos PT e EN
│   └── Themes/              cores e componentes da marca
├── installer/setup.iss      instalador Inno Setup (+ runtime .NET automático)
├── .github/workflows/       CI e publicação de releases
└── tools/                   gerador do ícone e utilitários
```

---

## Licença

MIT — ver [LICENSE](LICENSE).

© mamfo.net Software. Todos os direitos reservados.
