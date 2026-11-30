import { Component, computed, inject } from '@angular/core';
import { LiveService } from '../live.service';

@Component({
  selector: 'app-connection-state',
  host: { class: 'link-state small', '[class.on]': 'live.state()?.connected' },
  template: `<i></i>{{ text() }}`,
})
export class ConnectionState {
  protected readonly live = inject(LiveService);

  protected readonly text = computed(() => {
    if (this.live.serverDown()) return 'Server not running';
    const state = this.live.state();
    if (!state) return 'Checking';
    if (!state.connected) return 'X-Plane not connected';
    return `Connected${state.aircraft ? ': ' + state.aircraft : ''}`;
  });
}
