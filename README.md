<p align="center"><img src="src/Web/wwwroot/img/logo.png" alt="IntelliLine" width="520" /></p>

# IntelliLine

Projeto de Bloco: Desenvolvimento Back-End (Infnet).

Sistema de apontamento automático de produção e paradas para o chão de fábrica. Coleta eventos das máquinas e monta a linha do tempo de cada uma. O sistema também cuida de:

* classificação de paradas;
* ordens de produção;
* conciliação de contagens;
* manutenção;
* correções retroativas;
* indicadores de eficiência (OEE);
* análises e relatórios.

ASP.NET Core 8 com **Razor Pages** e **API REST**, persistência em **CSV**.

## Executar

```powershell
dotnet build IntelliLine.sln
dotnet run --project src/Web          # abre em http://localhost:5151
dotnet run --project testes/Testes    # 42 testes
```

Na primeira execução, o banco `dados/banco/` é criado a partir dos exemplos de `dados/` e já recebe um histórico de demonstração. Para recomeçar do zero, apague `dados/banco/`. O usuário atual (perfil) é escolhido na barra superior.

## Estrutura

```
src/
  Models          entidades, enums, regras locais, exceções
  Interfaces      contratos (repositórios, contexto, relógio, 12 serviços)
  Repositories    camada CSV, repositório append-only, contexto em memória
  Services        regras de negócio (UC01–UC18, RN01–RN10), um serviço por arquivo
  Web             Razor Pages, API /api, filtro de erros
testes/Testes     executor de testes sem dependências externas
dados/            CSVs de exemplo; dados/banco é o banco em uso
docs/             documentação
```

## Documentação

* [docs/Documentacao.md](docs/Documentacao.md): documentação completa do sistema (execução, arquitetura, modelo, regras, serviços, persistência, telas e API).
* [docs/TP4_Projeto.md](docs/TP4_Projeto.md): mudanças de requisitos (MR01–MR16), os 7 casos de uso detalhados reescritos, diagramas de classes, dicionário de dados, diagramas de sequência e de comunicação, cabeçalhos de métodos e implementação.
* [docs/TP5_Entrega.md](docs/TP5_Entrega.md): componentes restantes, rastreabilidade do requisito ao teste (RF01–RF23), arquitetura e persistência, roteiro de demonstração, testes e limitações.
* [docs/entrega/](docs/entrega/): entrega final consolidada (TP1 a TP5) em DOCX e PDF, com os diagramas de casos de uso, classes, sequência, comunicação, estados e objetos em `docs/entrega/diagramas` (fontes PlantUML) e o executor dos cenários em `docs/entrega/cenarios`.
