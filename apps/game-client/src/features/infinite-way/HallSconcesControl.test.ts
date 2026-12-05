// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import { httpRequest } from '../../shared/api/httpClient';
import type { RoomDto } from '../runs/types/runTypes';
import HallSconcesControl from './HallSconcesControl.vue';

vi.mock('../../shared/api/httpClient', () => ({ httpRequest: vi.fn() }));

describe('commande des bougies partagée', () => {
  it('requests the desired state and emits only the server-confirmed room state', async () => {
    vi.mocked(httpRequest).mockResolvedValueOnce({ roomId: 'hall', hallSconcesExtinguished: true });
    const panel = mount(HallSconcesControl, { props: { runId: 'run', room: { id: 'hall' } as RoomDto } });
    await panel.get('button').trigger('click');
    await flushPromises();
    expect(httpRequest).toHaveBeenCalledWith('/api/v2/runs/run/rooms/hall/hall-sconces',
      { method: 'PUT', body: JSON.stringify({ extinguished: true }) });
    expect(panel.emitted('changed')).toEqual([['hall', true]]);
  });

  it('does not alter the decoration after a failed request', async () => {
    vi.mocked(httpRequest).mockRejectedValueOnce(new Error('Pièce déjà quittée.'));
    const panel = mount(HallSconcesControl, {
      props: { runId: 'run', room: { id: 'hall', hallSconcesExtinguished: true } as RoomDto },
    });
    await panel.get('button').trigger('click');
    await flushPromises();
    expect(panel.get('[role=alert]').text()).toBe('Pièce déjà quittée.');
    expect(panel.emitted('changed')).toBeUndefined();
    expect(panel.get('button').text()).toBe('Rallumer les bougies');
  });
});
