import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { useQueryClient } from '@tanstack/react-query';
import { useEffect } from 'react';
import { getSession, useSession } from './session';

const RETRY_MS = 5000;

// Keeps one connection open while the customer is logged in. When the server says that an
// order changed, everything about orders and stock is read again.
export function useLiveOrders() {
  const queryClient = useQueryClient();
  const token = useSession()?.accessToken;

  useEffect(() => {
    if (!token) return;

    const refresh = () => {
      void queryClient.invalidateQueries({ queryKey: ['orders'] });
      void queryClient.invalidateQueries({ queryKey: ['products'] });
    };

    const connection = new HubConnectionBuilder()
      .withUrl('/api/orders/live', { accessTokenFactory: () => getSession()?.accessToken ?? '' })
      .configureLogging(LogLevel.None)
      .build();
    connection.on('orderChanged', refresh);

    let stopped = false;
    let timer: ReturnType<typeof setTimeout> | undefined;

    const connect = async () => {
      try {
        await connection.start();
        refresh(); // something may have changed while we were not listening
      } catch {
        if (!stopped) timer = setTimeout(connect, RETRY_MS);
      }
    };
    connection.onclose(() => {
      if (!stopped) timer = setTimeout(connect, RETRY_MS);
    });
    void connect();

    return () => {
      stopped = true;
      clearTimeout(timer);
      void connection.stop();
    };
  }, [token, queryClient]);
}
