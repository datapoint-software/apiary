import { Dialog } from '@angular/cdk/dialog';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Button, Confirmer, I18n, Status, Toaster, TranslatePipe } from '@datapoint/apiary-ui';
import { Api } from '../api/api';
import { AddressListView, ProtectionView } from '../api/models';
import { reloadEvery } from '../api/reload-every';
import { timeAgo } from '../api/time-ago';
import { WriteLock } from '../cluster/write-lock';
import { openDialog } from '../shell/open-dialog';
import { AddressListDialog } from './address-list-dialog';
import { LimitsDialog } from './limits-dialog';

interface LimitRow {
  readonly label: string;
  readonly value: string;
  readonly help: string;
}

interface ListRow {
  readonly list: AddressListView;
  readonly purpose: string;
  readonly downloaded: string;
}

const purposes: Readonly<Record<AddressListView['purpose'], string>> = {
  flag: 'Flagged in Security events',
  block: 'Blocked on every route',
  datacenter: 'Datacenter networks',
};

@Component({
  selector: 'ap-cluster-wide-panel',
  imports: [Button, Status, WriteLock, TranslatePipe],
  templateUrl: './cluster-wide-panel.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { style: 'display: contents' },
})
export class ClusterWidePanel {
  readonly view = input.required<ProtectionView>();
  private readonly api = inject(Api);
  private readonly dialog = inject(Dialog);
  private readonly confirmer = inject(Confirmer);
  private readonly toaster = inject(Toaster);
  private readonly i18n = inject(I18n);
  protected readonly lists = httpResource<AddressListView[]>(() => this.api.query('protection.list-address-lists'), { defaultValue: [] });
  private readonly refresh = reloadEvery(this.lists);
  protected readonly limitRows = computed<readonly LimitRow[]>(() => {
    const limits = this.view().limits;
    return [
      { label: 'Time to send headers', value: `${limits.headerTimeoutSeconds} s`, help: 'Slow clients that trickle headers to hold a connection open are cut off.' },
      { label: 'Slowest upload or download', value: `${limits.minimumBytesPerSecond.toLocaleString()} bytes/s`, help: 'Uploads and downloads slower than this, after a 5 s grace period, are closed.' },
      { label: 'Connections per address', value: limits.connectionsPerAddress.toLocaleString(), help: 'IPv6 per /64 network.' },
      { label: 'HTTP/2 and HTTP/3 streams per connection', value: limits.streamsPerConnection.toLocaleString(), help: '' },
      { label: 'Largest request headers', value: `${limits.headerKilobytes} KB`, help: 'Including cookies.' },
    ];
  });
  protected readonly tlsText = computed(() => (this.view().tls === 'modern' ? 'TLS 1.2 and 1.3' : 'TLS 1.3 only'));
  protected readonly unknownHostsText = computed(() =>
    this.view().unknownHosts === 'close' ? 'Closed without showing a certificate, so scanners of IP ranges learn nothing' : 'Apiary’s 404 page',
  );
  protected readonly listRows = computed<readonly ListRow[]>(() =>
    this.lists.value().map((list) => ({
      list,
      purpose: purposes[list.purpose],
      downloaded: list.loadedAt ? timeAgo(list.loadedAt) : '',
    })),
  );

  protected async editLimits(): Promise<void> {
    const saved = await openDialog<boolean, ProtectionView>(this.dialog, LimitsDialog, this.view());
    if (saved) {
      this.toaster.show(this.i18n.t('New connections use them on every replica.'), { heading: this.i18n.t('Limits saved') });
    }
  }

  protected async addList(): Promise<void> {
    const name = await openDialog<string, null>(this.dialog, AddressListDialog, null);
    if (name) {
      this.toaster.show(this.i18n.t('Each replica downloads it within a minute.'), { heading: this.i18n.t('List added') });
    }
  }

  protected async removeList(list: AddressListView): Promise<void> {
    const removed = await this.confirmer.confirm({
      heading: this.i18n.t('Remove {name}?', { name: list.name }),
      text: this.i18n.t('Addresses on it are no longer blocked or flagged, on every replica.'),
      confirm: this.i18n.t('Remove list'),
      busy: this.i18n.t('Removing…'),
      action: () => this.api.send('protection.remove-address-list', { id: list.id }),
    });
    if (removed) {
      this.toaster.show(this.i18n.t('{name} removed.', { name: list.name }));
    }
  }
}
