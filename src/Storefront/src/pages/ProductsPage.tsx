import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useDeferredValue, useState } from 'react';
import { api, type Product } from '../api';
import { addToCart, setQuantity, useCart } from '../cart';
import { MAX_QUANTITY } from '../cart-logic';
import { formatMoney } from '../format';
import { ErrorMessage, Pager, Quantity } from '../ui';

export function ProductsPage() {
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const term = useDeferredValue(search.trim());
  const { data, error, isPending } = useQuery({
    queryKey: ['products', 'list', term, page],
    queryFn: () => api.products(term, page),
    placeholderData: keepPreviousData, // no flicker while typing
  });

  return (
    <>
      <div className="page-head">
        <h1>Products</h1>
        <input
          type="search"
          aria-label="Search products"
          placeholder="Search products"
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPage(1);
          }}
        />
      </div>
      <ErrorMessage error={error} />
      {isPending && <p className="muted">Loading products…</p>}
      {data?.items.length === 0 && <p className="muted">No products match “{term}”.</p>}
      <ul className="products">
        {data?.items.map((product) => <ProductCard key={product.id} product={product} />)}
      </ul>
      {data && <Pager {...data} onChange={setPage} />}
    </>
  );
}

function ProductCard({ product }: { product: Product }) {
  const inCart = useCart()[product.id] ?? 0;
  const soldOut = product.stock === 0;
  const stockText = soldOut ? 'Sold out' : product.stock <= 5 ? `Only ${product.stock} left` : 'In stock';

  return (
    <li className="tag">
      <h2>{product.name}</h2>
      <p className="muted">{product.description}</p>
      <p className="price">{formatMoney(product.price)}</p>
      <div className="tag-foot">
        <span className={soldOut ? 'stock out' : product.stock <= 5 ? 'stock low' : 'stock'}>{stockText}</span>
        {inCart > 0 ? (
          <Quantity
            label={product.name}
            value={inCart}
            max={Math.min(product.stock, MAX_QUANTITY)}
            onChange={(quantity) => setQuantity(product.id, quantity)}
          />
        ) : (
          <button
            type="button"
            className="button"
            disabled={soldOut}
            aria-label={`Add ${product.name} to cart`}
            onClick={() => addToCart(product.id)}
          >
            Add to cart
          </button>
        )}
      </div>
    </li>
  );
}
