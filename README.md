# Gestão Grupo Desportivo e Recreativo de Cepões

Aplicação desktop em C# / .NET para a gestão interna do **Grupo Desportivo e Recreativo de Cepões** (Lamego), abrangendo secretaria, tesouraria, relatórios, cópias de segurança e atualizações automáticas.

![Licença](https://img.shields.io/badge/licen%C3%A7a-AGPL--3.0-blue)
![Plataforma](https://img.shields.io/badge/plataforma-Windows-lightgrey)
![Release](https://img.shields.io/github/v/release/Azevedo183/App-Gestao-GDRC)

---

## ✨ Funcionalidades

### 🏠 Início (Dashboard)
* Resumo imediato: **Sócios Ativos**, **Quotas em Atraso**, **Último Fecho de Bar** e **Saldo Disponível**.
* **Ações Rápidas**: Registar Quotas, Efetuar Fecho de Bar, Lista de Sócios e Registar Despesa.
* Tabela de **Atividade Recente & Últimos Movimentos**.
* Gráfico comparativo de **Receitas vs. Despesas** (últimos 6 meses).
* Painel de **Alertas** (sócios com quotas em atraso, cartões por entregar e contas com saldo negativo).

### 👥 Secretaria
* Gestão completa de sócios, estado de quotas e entrega de cartões.
* Pesquisa por nome ou número de sócio.
* Filtros rápidos: *Apenas sócios ativos*, *Com quota em atraso* e *Sem cartão entregue*.
* Atalhos práticos: duplo clique para abrir a ficha do sócio e botão direito para mais opções.
* Registo de novos sócios, pagamento de quotas e exportação direta para Excel.

### 💰 Tesouraria
* Controlo de múltiplas contas do clube (ex.: *Banco*, *Bar de Campo*, *Bar Principal*, *Caixa Clube*).
* Ações rápidas de caixa: **Fecho de Bar**, **Registar Despesa**, **Registar Receita** e **Transferência** entre contas.
* Histórico de movimentos e transações com pesquisa e filtros por tipo e conta.
* Gráfico de **Fluxo Mensal**.

### 📊 Relatórios
* Geração de documentos prontos para impressão ou arquivo em **PDF** e **Excel (.xlsx)**:
  * **Lista de Sócios**
  * **Sócios em Dívida**
  * **Mapa de Caixa**
  * **Despesas por Capa** (arquivo físico)
* Filtros por intervalo de datas, conta, capa de despesas e opção *Só sócios ativos*.

### ⚙️ Configurações
* **Quota Anual**: definição do valor da quota por ano civil.
* **Contas do Clube**: criação e gestão de contas com saldo inicial.
* **Cópias de Segurança**: backup automático ao fechar a aplicação, escolha da pasta de destino, backup manual e restauro.
* **Importação**: importação inicial de sócios a partir de ficheiro CSV.
* **Atualizações**: verificação e instalação de novas versões diretamente na aplicação.

---

## 🗂️ Estrutura do Projeto

```text
App-Gestao-GDRC/
├── Gdrc.Core/       # Modelos de domínio e lógica de negócio
├── Gdrc.Data/       # Persistência de dados e acesso à base de dados
├── Gdrc.Desktop/    # Interface gráfica desktop (WPF + Material Design)
├── Gdrc.Tests/      # Testes automatizados
├── Gdrc.slnx        # Solução .NET
└── publicar.ps1     # Script PowerShell para publicação / release
