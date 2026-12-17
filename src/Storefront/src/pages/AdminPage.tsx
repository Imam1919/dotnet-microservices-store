import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { api, type Product } from '../api';
import { formatMoney } from '../format';
import { ErrorMessage, Pager } from '../ui';

export function AdminPage() {
  const [page, setPage] = useState(1);
  const { data, error } = useQuery({
    queryKey: ['products', 'list', '', page],
    queryFn: () => api.products('', page),
  });

  return (
    <>
      <div className="page-head">
        <h1>Stock</h1>
      </div>
      <ErrorMessage error={error} />
      <div className="cart">
        <div>
          <ul className="lines">
            {data?.items.map((product) => <StockRow key={product.id} product={product} />)}
          </ul>
          {data && <Pager {...data} onChange={setPage} />}
        </div>
        <NewProduct />
      </div>
    </>
  );
}

function StockRow({ product }: { product: Product }) {
  const queryClient = useQueryClient();
  const [change, setChange] = useState('');
  const adjust = useMutation({
    mutationFn: () => api.adjustStock(product.id, Number(change)),
    onSuccess: () => {
      setChange('');
      return queryClient.invalidateQueries({ queryKey: ['products'] });
    },
  });

  return (
    <li>
      <div>
        <strong>{product.name}</strong>
        <span className="muted">
          {formatMoney(product.price)}, {product.stock} in stock
        </span>
        {adjust.error && <span className="error-text">{adjust.error.message}</span>}
      </div>
      <form
        className="adjust"
        onSubmit={(e) => {
          e.preventDefault();
          adjust.mutate();
        }}
      >
        <input
          type="number"
          step="1"
          required
          placeholder="+10 or -1"
          aria-label={`Change stock of ${product.name}`}
          value={change}
          onChange={(e) => setChange(e.target.value)}
        />
        <button className="button" disabled={adjust.isPending}>
          Update
        </button>
      </form>
    </li>
  );
}

function NewProduct() {
  const queryClient = useQueryClient();
  const create = useMutation({
    mutationFn: api.createProduct,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['products'] }),
  });

  return (
    <form
      className="panel"
      onSubmit={(e) => {
        e.preventDefault();
        const form = e.currentTarget;
        const data = new FormData(form);
        create.mutate(
          {
            name: String(data.get('name')),
            description: String(data.get('description')) || null,
            price: Number(data.get('price')),
            stock: Number(data.get('stock')),
          },
          { onSuccess: () => form.reset() },
        );
      }}
    >
      <h2>Add a product</h2>
      <label>
        Name
        <input name="name" required maxLength={200} />
      </label>
      <label>
        Description
        <input name="description" maxLength={2000} />
      </label>
      <label>
        Price
        <input name="price" type="number" min="0.01" max="1000000" step="0.01" required />
      </label>
      <label>
        Stock
        <input name="stock" type="number" min="0" max="1000000" step="1" required />
      </label>
      <ErrorMessage error={create.error} />
      {create.isSuccess && <p role="status">{create.data.name} was added.</p>}
      <button className="button wide" disabled={create.isPending}>
        Add product
      </button>
    </form>
  );
}
