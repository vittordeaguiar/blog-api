# Blog API

[English version](./README_en.md)

![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-7-DC382D?logo=redis&logoColor=white)
![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)

API REST de um blog, feita em .NET 9 com Clean Architecture, e um front-end em React que a consome. É um projeto de portfólio.

O que dá para fazer:

- Cadastrar usuário, fazer login e receber um token JWT.
- Criar, editar, listar com paginação e excluir posts. Só o autor ou um admin altera um post.
- Organizar posts em categorias, que só um admin cria ou exclui.

![Documentação da API na interface do Scalar](https://github.com/user-attachments/assets/d000ecc9-3d66-4a2a-8b9d-d88e74000acf)

## Como executar

### 1. Gere a chave JWT

A chave que assina os tokens não fica no repositório. Gere a sua num arquivo `.env`, que o Git ignora:

```bash
git clone https://github.com/vittordeaguiar/blog-api.git
cd blog-api
echo "JWT_SECRET_KEY=$(openssl rand -base64 32)" > .env
```

No Windows, rode esses comandos no Git Bash, que já traz o `openssl`.

### 2a. Tudo no Docker

```bash
docker compose up -d
```

Sobe a API, o PostgreSQL e o Redis, e as migrations rodam na inicialização. A API fica em `http://localhost:8080` e a documentação interativa em `http://localhost:8080/scalar/v1`.

### 2b. API pelo SDK do .NET 9

O Docker sobe só o banco e o Redis, e a chave vai para o User Secrets, que fica fora da pasta do projeto:

```bash
docker compose up -d postgres redis
dotnet user-secrets set "JwtSettings:SecretKey" "$(openssl rand -base64 32)" --project src/BlogAPI.API
dotnet run --project src/BlogAPI.API
```

Para subir sem o Redis, defina a variável de ambiente `RedisSettings__Enabled=false` antes do `dotnet run`.

### 3. Front-end (opcional)

Com a API no ar e o Node.js 20.19+ ou 22.12+:

```bash
cd web
npm install
npm run dev
```

Abre em `http://localhost:5173`, com login, lista de posts, detalhe do post e editor em Markdown. O cadastro de usuário é feito pela API.

## Testes

```bash
dotnet test
```

São mais de 80 testes unitários com xUnit, Moq e FluentAssertions. Eles cobrem as entidades do domínio, os serviços de posts, categorias e autenticação, o gerador de slugs, o hash de senha e o tratamento de erros. Não precisam de banco, de Redis nem da chave JWT.

## Arquitetura

```mermaid
flowchart TD
    API[API<br/>controllers, rate limiting, tratamento de erros] --> Application
    API --> Infrastructure
    Infrastructure[Infrastructure<br/>EF Core, Redis, JWT, BCrypt] --> Application
    Application[Application<br/>serviços, DTOs, mapeamentos] --> Domain
    Infrastructure --> Domain
    Domain[Domain<br/>entidades, validadores, interfaces]
```

As dependências apontam sempre para o domínio. Os serviços da `Application` conhecem só interfaces, como `IPostRepository` e `ICacheService`, e a `Infrastructure` implementa essas interfaces. Por isso os testes trocam o banco por mocks, e o cache pode ser desligado sem mudar os serviços.

```
src/
├── BlogAPI.API/             # controllers, Program.cs, rate limiting
├── BlogAPI.Application/     # serviços, DTOs, perfis do AutoMapper
├── BlogAPI.Domain/          # entidades, validadores, interfaces
└── BlogAPI.Infrastructure/  # EF Core, migrations, Redis, JWT, BCrypt
tests/BlogAPI.UnitTests/
web/                         # React 19, TypeScript, Vite, Tailwind
```

### Decisões

- **Validação no domínio:** as entidades se validam ao serem criadas e alteradas, com FluentValidation. Uma entidade inválida não chega ao banco, venha de onde vier.
- **Cache-aside:** `GetOrSetAsync` procura no Redis e, se não achar, busca no banco e guarda o resultado. Criar, editar ou excluir um post apaga o cache de posts, e o mesmo vale para as categorias. Listas de posts duram 5 minutos, um post 10 e as categorias 60.
- **Rate limiting por IP:** com o Redis ligado, os acessos ficam num Sorted Set com janela deslizante de 60 segundos, então várias instâncias dividem a mesma contagem. Sem o Redis, a contagem fica na memória. O limite é de 100 requisições por minuto, ou 1000 em desenvolvimento, e acima dele a API responde 429.
- **Redis opcional:** se o Redis cair, a API continua respondendo pelo banco. As respostas ficam mais lentas, porque cada operação espera o tempo limite do Redis.
- **Erros:** um tratador global responde em Problem Details. Senha errada devolve 401, dado inválido devolve 400, e só o que é inesperado devolve 500, sem expor o detalhe interno.
- **JWT:** o token leva o id e o papel do usuário e vale por 8 horas, então a API não guarda sessão.

## Endpoints

| Método | Rota | Acesso |
| --- | --- | --- |
| POST | `/v1/auth/register` | público |
| POST | `/v1/auth/login` | público |
| GET | `/api/v1/posts?page=1&pageSize=10` | público |
| GET | `/api/v1/posts/{slug}` | público |
| POST | `/api/v1/posts` | autenticado |
| PUT | `/api/v1/posts/{id}` | autor do post ou admin |
| DELETE | `/api/v1/posts/{id}` | autor do post ou admin |
| GET | `/v1/categories` | público |
| POST | `/v1/categories` | admin |
| DELETE | `/v1/categories/{id}` | admin |

Exemplo, do cadastro ao primeiro post:

```bash
curl -X POST http://localhost:8080/v1/auth/register \
  -H "Content-Type: application/json" \
  -d '{"name": "Ana Souza", "email": "ana@example.com", "password": "SenhaDeTeste123"}'

curl -X POST http://localhost:8080/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email": "ana@example.com", "password": "SenhaDeTeste123"}'

# troque <token> pelo valor devolvido no login
curl -X POST http://localhost:8080/api/v1/posts \
  -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" \
  -d '{"title": "Meu primeiro post", "content": "Conteúdo do post aqui."}'
```

### Primeiro admin

O cadastro sempre cria um `Author`, mesmo que o pedido traga outro papel. Para ter um admin, cadastre o usuário e troque o papel dele direto no banco, com os contêineres no ar:

```bash
docker compose exec postgres psql -U postgres -d blogapi_dev \
  -c "UPDATE \"Users\" SET \"Role\" = 'Admin' WHERE \"Email\" = 'ana@example.com';"
```

Depois faça login de novo, porque o papel vai dentro do token.

## Configuração

| Variável de ambiente | Para que serve |
| --- | --- |
| `JwtSettings__SecretKey` | Chave que assina os tokens. Obrigatória, com no mínimo 32 caracteres. |
| `ConnectionStrings__DefaultConnection` | Conexão com o PostgreSQL. |
| `RedisSettings__Enabled` | `true` liga o Redis, `false` desliga. |
| `RedisSettings__ConnectionString` | Endereço do Redis. |
| `RedisSettings__Password` | Senha do Redis. |

Sem a chave JWT, a API não sobe e o erro diz o que configurar. No Docker Compose, essa variável recebe o `JWT_SECRET_KEY` do `.env`. As senhas do PostgreSQL e do Redis que aparecem no repositório são só dos contêineres locais.

## Front-end

![Página inicial do front-end no tema escuro](https://github.com/user-attachments/assets/cfc30f6f-5797-4a8e-b4f8-00e94753c89c)

![Editor de post com categorias e Markdown](https://github.com/user-attachments/assets/aa1802d5-cf94-41b5-b773-69117a0dcec8)

## Contato

[github.com/vittordeaguiar](https://github.com/vittordeaguiar)

Projeto feito para estudo e portfólio. Fique à vontade para usar o código como referência.
