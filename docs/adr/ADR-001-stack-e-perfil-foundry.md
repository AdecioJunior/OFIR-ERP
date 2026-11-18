# ADR-001 — Stack e perfil de aplicação do Foundry no OFIR

Status: Accepted para a stack e o perfil abaixo, conforme orientação explícita do usuário em 17/11/2026. Revisão técnica das implementações e aceite do piloto permanecem próprios de suas entregas.

## Contexto

O Foundry fornecido ao projeto conserva referências antigas a Delphi/mORMot2. O OFIR já utiliza C#/.NET 10, ASP.NET Core/Blazor Interactive Server, Razor Pages administrativas, MudBlazor, PostgreSQL 18, Npgsql, Dapper e DbUp, com dados e fluxos em validação local. O usuário confirmou que essas referências antigas devem ser desconsideradas para o OFIR e autorizou as demais adequações de engenharia.

## Decisão

Manter a stack atual. Aplicar os princípios do Foundry e seus controles de integridade, segurança, revisão, contratos, operação e conhecimento dentro dessa stack. Schema é governado por migrations SQL DbUp versionadas e exclusivas do deploy; o runtime não recebe permissão de DDL. UUIDs e chaves compostas preservam identidade, isolamento e integridade dos históricos. Os campos de auditoria seguem a semântica do registro: eventos imutáveis conservam instante/autor/operação; agregados mutáveis conservam versão e os carimbos aplicáveis.

A interface Server usa sessão por cookie HttpOnly/Secure/SameSite e antiforgery, com autorização por unidade no servidor. A API interna explicita essa autenticação em seu contrato. Autenticação bearer/OAuth para integração externa continua vinculada à ERP-053 e não é substituída por cookie de navegador. A borda JSON usa camelCase, preservando a convenção existente; contratos e códigos de erro são versionados.

Hash de senha permanece no `PasswordHasher` do ASP.NET Core, com salt e formato do framework, verificação/rehash e invalidação de sessão existentes. Atualização do framework e revisão da política acompanham segurança; não introduzir criptografia própria. Exceções tipadas existentes de aplicação são traduzidas na borda; regras puras novas retornam resultados tipados e não dependem de HTTP/banco.

## Alternativas

Migrar para Delphi/mORMot2, trocar a interface ou gerar tabelas no startup imporia custo e risco aos contratos existentes sem resolver as lacunas auditadas. A adoção literal dessas referências antigas foi descartada pelo usuário. Também foi descartada uma refatoração integral sem fronteira funcional, que dificultaria a revisão dos ajustes.

## Consequências e revisão

Os desvios de tecnologia/ORM deixam de ser exigências de migração do OFIR. Os demais achados seguem o plano de adequação e exigem evidência. A extração de regras puras é gradual e testada, preservando transações e módulos proprietários. Rever este ADR ao alterar hospedagem, canal de integração externa, autenticação ou modelo de persistência.

O Foundry de origem permanece sem alterações; este é o perfil explícito do produto, autorizado pelo responsável.
