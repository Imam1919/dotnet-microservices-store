# Results

A run of the whole store in Docker on 17 December 2026. The data was added through the store's own
APIs and website, so every order went through Orders, Catalog, Payments and RabbitMQ.

The customers are made up, and no real money is involved.

## Summary

| | |
|---|---|
| Containers running | 9 |
| Products in the catalog | 15 (12 added in this run) |
| Demo customers added | 4 |
| Orders placed | 15 |
| Confirmed | 11, worth SAR 10,713.00 |
| Cancelled, card declined | 3 |
| Cancelled, not enough stock | 1 |

## Orders

| Order | Customer | Total (SAR) | Result |
|---|---|---:|---|
| 2345936A | Sara | 546.00 | Confirmed |
| D8DBB829 | Sara | 758.00 | Confirmed |
| 1FCBEE98 | Sara | 699.00 | Cancelled: card declined |
| A327DFDA | Sara | 2,386.00 | Confirmed |
| D72A4D38 | Omar | 3,140.00 | Confirmed |
| F6AE0385 | Omar | 298.00 | Confirmed |
| 4B0EBB98 | Omar | 899.00 | Cancelled: card declined |
| C87D23B9 | Lina | 418.00 | Confirmed |
| AE335361 | Lina | 888.00 | Confirmed |
| E1E032B5 | Lina | 279.00 | Confirmed |
| D485AD95 | Yusuf | 349.00 | Confirmed |
| 8EE66687 | Yusuf | 279.00 | Cancelled: not enough stock |
| 26AEFB28 | Yusuf | 1,104.00 | Confirmed |
| E94E43D7 | Yusuf | 1,850.00 | Cancelled: card declined |
| 4ADE2E02 | Sara | 547.00 | Confirmed (placed in the website, see below) |

## What this shows

- **No overselling.** There was one smart speaker. Lina bought it, and Yusuf's order for another one was
  cancelled with "Not enough stock: Smart speaker".
- **A declined card gives the stock back.** Yusuf's standing desk was reserved, the card was declined, and
  the stock went back to 4.
- **An order survives a restart.** The services restarted while order 2345936A was being processed. It was
  waiting for its payment, and finished by itself once they were back.

## Docker

![Containers in Docker Desktop](screenshots/docker.jpg)

## The shop

Products, with low stock and sold out marked:

![Product list](screenshots/products.png)

Search:

![Search](screenshots/search.png)

Login:

![Login](screenshots/login.png)

Cart, with the two test cards:

![Cart](screenshots/cart.png)

## An order, step by step

Right after ordering. The page updates by itself:

![Order in progress](screenshots/order-in-progress.png)

A moment later:

![Order confirmed](screenshots/order-confirmed.png)

An order with a declined card:

![Order cancelled](screenshots/order-cancelled.png)

All orders of one customer:

![Order list](screenshots/orders.png)

## Admin

Changing stock and adding products:

![Stock page](screenshots/admin-stock.png)

## Behind the scenes

The same order (4ADE2E02) in Jaeger: 13 steps through 4 services in 2.7 seconds. Most of that time is
waiting, because each service looks for new messages to send once per second.

![Trace of one order](screenshots/trace.png)

The queues in RabbitMQ. Every `.dead` queue is empty, so no message failed for good:

![RabbitMQ queues](screenshots/rabbitmq.png)

The API page:

![Swagger](screenshots/swagger.png)
