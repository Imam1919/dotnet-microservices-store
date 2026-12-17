# Dotnet Store

An online store built as small services with .NET 10, SQL Server, RabbitMQ, React and Docker.

A small shop would not need microservices: one application would be simpler and cheaper to run.
I chose them here to learn and show the patterns that larger systems depend on.

## Screenshots

The shop:

![Product list](docs/screenshots/products.png)

| Order being processed | Order confirmed |
|---|---|
| ![Order in progress](docs/screenshots/order-in-progress.png) | ![Order confirmed](docs/screenshots/order-confirmed.png) |

All services running in Docker:

![Containers in Docker Desktop](docs/screenshots/docker.jpg)

One order followed through every service, in Jaeger:

![Trace of one order](docs/screenshots/trace.png)

More pictures and the results of a test run are in [docs/RESULTS.md](docs/RESULTS.md).

## Services

| Service | Job |
|---|---|
| Gateway | The only public address: http://localhost:5100 |
| Storefront | The shop website, in React and TypeScript |
| Identity | Accounts, login and roles |
| Catalog | Products, prices and stock |
| Orders | Placing and reading orders |
| Payments | Charging the customer (simulated) |

Open the shop at http://localhost:5100, or try every API at http://localhost:5100/swagger. Pick a service at the top right.
See the path of an order through all services at http://localhost:16686 (Jaeger).
RabbitMQ's own page is at http://localhost:15672 (user `store`, password in `.env`).

The services share two small libraries with no business rules in them:
`src/Store.Messaging` (sending and receiving messages) and `src/Store.Web` (checking logins).

## Who may do what

| | Visitor | Customer | Admin |
|---|---|---|---|
| See products | yes | yes | yes |
| Place orders, see own orders | | yes | yes |
| See any order or payment, change products | | | yes |

The admin account is `admin@store.test`, with the password from `.env`.

## What happens to an order

1. Orders saves the order as `Pending`, together with an `order.placed` message.
2. Catalog receives it and reserves the stock for the whole order, or for none of it.
3. Catalog answers `stock.reserved` or `stock.rejected`.
4. If there is no stock, the order is `Cancelled`. Otherwise Orders sends `payment.requested`.
5. Payments charges the customer and answers `payment.succeeded` or `payment.failed`.
6. On success the order is `Confirmed`. On failure it is `Cancelled`, and Orders sends
   `order.cancelled` so Catalog gives the stock back.

The order page follows these steps live, without reloading.

No real money is involved. Choose the accepted or the declined test card in the cart.

## Run it

You need [Docker Desktop](https://www.docker.com/products/docker-desktop/).

1. Copy `.env.example` to `.env` and set the passwords.
2. Run `docker compose up --build`.

The databases and sample products are created on the first start.
Your data is kept in Docker volumes, so it is still there after `docker compose down`.
`docker compose down -v` deletes it.

## Change the storefront

You need [Node.js](https://nodejs.org). Keep Docker running for the APIs, then in `src/Storefront`:

```
npm install
npm run dev
```

Open http://localhost:5173. Changes show up as soon as you save a file. `npm test` runs its tests.

## Run the tests

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), and Docker for the integration tests.

```
dotnet test
```

- **Fast tests** run each API in memory, with SQLite in place of SQL Server and no RabbitMQ.
- **Integration tests** (`tests/Integration.Tests`) start a real SQL Server and RabbitMQ in throwaway
  containers and send orders through all services. They do not touch the store you run yourself.

Without Docker, run only the fast ones: `dotnet test --filter Category!=Integration`

GitHub Actions (`.github/workflows/ci.yml`) runs all tests and builds every image on each push.

## Design decisions

- **Each service owns its database.** Orders never reads Catalog's tables. It asks Catalog's API.
- **The server decides the price.** Clients send only product ids and quantities.
- **Orders keep a copy of the product name and price,** so old orders stay correct when a product changes.
- **If Catalog is down, Orders answers 503** with a clear message.
- **Outbox:** a message is saved in the same transaction as the order and sent afterwards, so it is not lost when RabbitMQ is down.
- **Inbox:** a message can arrive twice. Each service remembers the ids it has handled and skips repeats.
- **No overselling:** stock is checked and taken in one SQL statement, so two orders cannot both get the last item.
- **Identity signs login tokens with a private key.** The other services check them with the public key, so they can verify a token but never create one.
- **Every service checks the token itself.** Getting around the gateway does not help an attacker.
- **Closed by default:** an endpoint needs a login unless it says otherwise.
- **The customer comes from the token,** never from the request. Someone else's order answers "not found".
- **Live status with SignalR:** the server sends only "this order changed". The browser then reads the order through the normal API, which checks who may see it. If the connection fails, the page asks every 10 seconds instead.
- **The browser is told after the database commit,** so it never reads the old status.
- **One address for website and APIs,** so the browser needs no cross-origin (CORS) exceptions.
- **Password guessing** is slowed down twice: 10 tries per minute per address, and a locked account after 5 wrong passwords.
- **Saga:** one transaction cannot cover three databases, so a failed payment is undone by an opposite action: giving the stock back.
- **Orders leads the saga.** Payments knows nothing about stock, and Catalog knows nothing about payments.
- **No double charge:** the order id is sent to the gateway as an idempotency key, and the database allows one payment per order.
- **Broken messages** wait 5 seconds in a `.retry` queue, outside the main queue, so they never hold up healthy orders. After 5 retries they move to a `.dead` queue.
- **One trace per order:** the trace id is saved with each outbox message and sent along in RabbitMQ, so a trace continues across services.

### Known limits

- An order has no time limit. If its message ends in a `.dead` queue, the order waits and keeps its stock until someone steps in.
- A login token stays valid for an hour, even if the account loses its role. There is no refresh token or logout on the server.
- The browser keeps the login token in `sessionStorage`, where an injected script could read it. An HttpOnly cookie would be safer.
- Live updates work with one copy of Orders. Several copies would need a shared backplane such as Redis.
- There is no HTTPS. A real deployment needs it in front of the gateway.
- Old rows in `OutboxMessages` and `ProcessedMessages` are never deleted.

## Progress

- [x] Step 1: Catalog and Orders
- [x] Step 2: RabbitMQ, stock reservation, outbox and duplicate handling
- [x] Step 3: Payments, and releasing stock when a payment fails
- [x] Step 4: Identity and the gateway
- [x] Step 5: React storefront
- [x] Step 6: SQL Server integration tests, GitHub Actions and tracing

This is a learning project, so run it only on your own computer.
