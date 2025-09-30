# UpdateGameOwnersLambda - Função para Atualizar Popularidade de Jogos

## 📖 Sobre o Projeto

**UpdateGameOwnersLambda** é uma função serverless desenvolvida em .NET 8, projetada para ser executada na AWS Lambda. Sua função específica é ouvir eventos de compras bem-sucedidas e atualizar um contador de popularidade (`OwnershipCount`) para cada jogo vendido.

Este componente desempenha um papel vital na arquitetura orientada a eventos, garantindo que as métricas de popularidade dos jogos sejam atualizadas em tempo real e que essas atualizações sejam propagadas para outros sistemas, como o motor de busca.

## ✨ Arquitetura e Funcionamento

A função opera de forma assíncrona e executa um processo de duas etapas, orquestrado por eventos:

1.  **Gatilho por Compra**: A função é acionada (`triggered`) por uma fila **AWS SQS** que está inscrita no tópico SNS de "checkout bem-sucedido" (`success-checkout`). Isso garante que a função seja executada para cada compra finalizada na plataforma.

2.  **Etapa 1: Atualização no Banco de Dados**:

      - A Lambda consome a mensagem da fila, extraindo a lista de `GameIds` dos jogos que foram comprados.
      - Ela se conecta diretamente à coleção `games` no **MongoDB**.
      - Utilizando uma única operação `UpdateManyAsync`, ela incrementa em `+1` o campo `OwnershipCount` de todos os jogos presentes na lista.

3.  **Etapa 2: Propagação do Evento de Atualização**:

      - Após incrementar o contador, a função busca os documentos completos dos jogos que acabaram de ser atualizados no MongoDB.
      - Ela então publica, um por um, os objetos atualizados dos jogos em outro tópico SNS, o `game-events-topic`.
      - Esta republicação é crucial, pois notifica outros serviços (como o `GameIndexerLambda`) que os dados de um jogo foram alterados, permitindo que eles processem a versão mais recente e mantenham a consistência dos dados em toda a plataforma (por exemplo, no Elasticsearch).

Este fluxo garante que a atualização das métricas seja robusta, desacoplada e que os dados atualizados sejam retransmitidos para sincronização em outros sistemas.

## 🚀 Tecnologias Utilizadas

  - **.NET 8**: Framework de desenvolvimento da função.
  - **AWS Lambda**: Plataforma de computação serverless.
  - **AWS SQS (Simple Queue Service)**: Utilizado como o gatilho (trigger) para a função.
  - **AWS SNS (Simple Notification Service)**: Usado para receber o evento inicial de compra e para publicar o evento de atualização do jogo.
  - **MongoDB**: O banco de dados onde o contador de popularidade (`OwnershipCount`) é atualizado.
  - **AWS SDK for .NET**: Para interagir com os serviços da AWS (SNS).
  - **MongoDB.Driver**: Biblioteca para comunicação com o banco de dados MongoDB.

## ⚙️ Configuração e Deploy

Para funcionar corretamente, a função depende de variáveis de ambiente e de um deploy configurado.

### Variáveis de Ambiente

As seguintes variáveis de ambiente devem ser configuradas no console da AWS Lambda:

  - **`MONGODB_CONNECTION_STRING`**: (Obrigatória) A string de conexão para o cluster do MongoDB.
  - **`GAME_EVENTS_TOPIC_ARN`**: (Obrigatória) O ARN do tópico SNS para onde os dados atualizados dos jogos serão publicados.

### Configurações de Deploy

O arquivo `aws-lambda-tools-defaults.json` contém as configurações padrão para o deploy:

  - **`function-name`**: `fiap-update-game-ownership-count`
  - **`function-handler`**: `UpdateGameOwnersLambda::UpdateGameOwnersLambda.Function::FunctionHandler`
  - **`function-role`**: `arn:aws:iam::668191888432:role/PublishToGameEventsRole`. O IAM Role associado deve ter permissões para:
      - Ler e deletar mensagens da fila SQS de origem (`success-checkout`).
      - Publicar mensagens no tópico SNS de destino (`game-events-topic`).
      - Acessar o cluster do MongoDB (geralmente através de configuração de VPC e Security Groups).
      - Escrever logs no CloudWatch.

### Passos para o Deploy via CLI

1.  **Instale a ferramenta global da AWS Lambda (se ainda não tiver):**

    ```bash
    dotnet tool install -g Amazon.Lambda.Tools
    ```

2.  **Configure as variáveis de ambiente no console da AWS Lambda após o primeiro deploy.**

3.  **Navegue até a pasta do projeto `UpdateGameOwnersLambda` e execute o comando de deploy:**

    ```bash
    cd UpdateGameOwnersLambda
    dotnet lambda deploy-function
    ```

    A CLI usará as configurações do arquivo `aws-lambda-tools-defaults.json` para empacotar e implantar a função na sua conta AWS.
