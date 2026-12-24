import { LitElement, css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbElementMixin } from "@umbraco-cms/backoffice/element-api";
import { UUIInputElement, UUISelectElement } from "@umbraco-cms/backoffice/external/uui";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { umbConfirmModal } from "@umbraco-cms/backoffice/modal";
import {
  getDnsProvidersByProviderKeyZones,
  getDnsProvidersByProviderKeyZonesByZoneIdByEngineRecords,
  postDnsProvidersByProviderKeyZonesByZoneIdByEngineRecords,
  deleteDnsProvidersByProviderKeyZonesByZoneIdByEngineRecordsByRecordId,
  type DnsProviderModel,
  type DnsVerificationRecordModel,
  type DnsZoneModel,
} from "../api/index.js";
import { extractErrorMessage } from "./errors.js";

const TEXT = {
  google: {
    help: "Adds a TXT record to the domain. Paste the google-site-verification value Search Console shows for a Domain property.",
    placeholder: "google-site-verification=...",
  },
  bing: {
    help: "Adds a CNAME record named after the code, pointing to verify.bing.com.",
    placeholder: "e.g. 7B5625FF68322EE169CF17B5C4D878B3",
  },
};

/** The DNS verification records for one search engine, shown only when a DNS provider is installed. */
@customElement("crumpled-dns-records")
export class CrumpledDnsRecordsElement extends UmbElementMixin(LitElement) {
  @property()
  engine: "google" | "bing" = "google";

  @property({ attribute: false })
  providers: DnsProviderModel[] = [];

  @state()
  private _providerKey = "";

  @state()
  private _zones: DnsZoneModel[] = [];

  @state()
  private _zoneId = "";

  @state()
  private _records: DnsVerificationRecordModel[] = [];

  @state()
  private _busy = false;

  @state()
  private _error = "";

  #notificationContext?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;

  constructor() {
    super();

    this.consumeContext(UMB_NOTIFICATION_CONTEXT, (notificationContext) => {
      this.#notificationContext = notificationContext;
    });
  }

  override firstUpdated() {
    const provider = this.providers.find((p) => p.isConfigured);
    if (provider) {
      this.#selectProvider(provider.key);
    }
  }

  async #selectProvider(providerKey: string) {
    this._providerKey = providerKey;
    this._zones = [];
    this._zoneId = "";
    this._records = [];
    this._error = "";
    this._busy = true;

    const { data, error } = await getDnsProvidersByProviderKeyZones({ path: { providerKey } });
    this._busy = false;

    // The selection may have changed while this was loading.
    if (providerKey !== this._providerKey) {
      return;
    }
    if (error || !data) {
      this._error = extractErrorMessage(error, "Could not read the domains from the DNS provider.");
      return;
    }

    this._zones = [...data.zones];
    if (this._zones.length) {
      await this.#selectZone(this._zones[0].id);
    }
  }

  #path(zoneId = this._zoneId) {
    return { providerKey: this._providerKey, zoneId, engine: this.engine };
  }

  async #selectZone(zoneId: string) {
    this._zoneId = zoneId;
    this._records = [];
    this._error = "";
    this._busy = true;

    const { data, error } = await getDnsProvidersByProviderKeyZonesByZoneIdByEngineRecords({ path: this.#path(zoneId) });
    this._busy = false;

    if (zoneId !== this._zoneId) {
      return;
    }
    if (error || !data) {
      this._error = extractErrorMessage(error, "Could not read the DNS records.");
      return;
    }

    this._records = [...data.records];
  }

  #notify(color: "positive" | "danger", headline: string, message: string) {
    this.#notificationContext?.peek(color, { data: { headline, message } });
  }

  #onAdd = async () => {
    const codeInput = this.shadowRoot?.querySelector<UUIInputElement>("#code");
    const personNameInput = this.shadowRoot?.querySelector<UUIInputElement>("#person-name");
    const code = (codeInput?.value as string)?.trim();
    const personName = (personNameInput?.value as string)?.trim();
    const commentInput = this.shadowRoot?.querySelector<UUIInputElement>("#comment");
    const comment = (commentInput?.value as string)?.trim() || null;
    if (!code || !personName || this._busy) {
      return;
    }

    this._busy = true;
    const { error } = await postDnsProvidersByProviderKeyZonesByZoneIdByEngineRecords({
      path: this.#path(),
      body: { code, personName, comment },
    });
    this._busy = false;

    if (error) {
      this.#notify("danger", "Failed to add", extractErrorMessage(error, "Could not add the DNS record."));
      return;
    }

    if (codeInput) {
      codeInput.value = "";
    }
    if (personNameInput) {
      personNameInput.value = "";
    }
    if (commentInput) {
      commentInput.value = "";
    }
    this.#notify("positive", "Added", "The DNS record is in place. It can take a few minutes to be visible.");
    await this.#selectZone(this._zoneId);
  };

  async #onRemove(record: DnsVerificationRecordModel) {
    try {
      await umbConfirmModal(this, {
        headline: "Remove DNS record",
        content: `Delete the record for ${record.name}? Verification that relies on it will be lost.`,
        color: "danger",
        confirmLabel: "Remove",
      });
    } catch {
      return; // cancelled
    }

    this._busy = true;
    const { error } = await deleteDnsProvidersByProviderKeyZonesByZoneIdByEngineRecordsByRecordId({
      path: { ...this.#path(), recordId: record.recordId },
    });
    this._busy = false;

    if (error) {
      this.#notify("danger", "Failed to remove", extractErrorMessage(error, "Could not remove the DNS record."));
    } else {
      this.#notify("positive", "Removed", "The DNS record was deleted.");
    }
    await this.#selectZone(this._zoneId);
  }

  override render() {
    const configured = this.providers.filter((p) => p.isConfigured);

    if (!configured.length) {
      const names = this.providers.map((p) => p.displayName).join(", ");
      return html`<p class="note">${names} is installed but not set up yet. Add its API credentials to the site settings.</p>`;
    }

    return html`
      <p>${TEXT[this.engine].help}</p>

      <div class="row">
        ${configured.length > 1
          ? html`<uui-select
              label="DNS provider"
              .options=${configured.map((p) => ({ name: p.displayName, value: p.key, selected: p.key === this._providerKey }))}
              @change=${(e: Event) => this.#selectProvider((e.target as UUISelectElement).value as string)}
            ></uui-select>`
          : nothing}
        ${this._zones.length
          ? html`<uui-select
              label="Domain"
              .options=${this._zones.map((z) => ({ name: z.name, value: z.id, selected: z.id === this._zoneId }))}
              @change=${(e: Event) => this.#selectZone((e.target as UUISelectElement).value as string)}
            ></uui-select>`
          : nothing}
      </div>

      ${this._error ? html`<p class="error">${this._error}</p>` : nothing}
      ${this._busy ? html`<uui-loader></uui-loader>` : nothing}
      ${!this._busy && !this._error && !this._zones.length
        ? html`<p class="note">The DNS provider has no domains to manage.</p>`
        : nothing}
      ${this._zoneId ? this.#renderRecords() : nothing}
    `;
  }

  #renderRecords() {
    return html`
      <uui-ref-list>
        ${this._records.map(
          (record) => html`
            <uui-ref-node
              name=${record.personName ?? "Added outside Umbraco"}
              detail=${[
                record.code,
                record.dateAdded ? `added ${new Date(record.dateAdded).toLocaleDateString()}` : "",
                record.comment ?? "",
              ]
                .filter(Boolean)
                .join(" · ")}
            >
              <uui-action-bar slot="actions">
                <uui-button label="Remove" color="danger" ?disabled=${this._busy} @click=${() => this.#onRemove(record)}></uui-button>
              </uui-action-bar>
            </uui-ref-node>
          `
        )}
      </uui-ref-list>

      <div class="row">
        <uui-input id="code" placeholder=${TEXT[this.engine].placeholder} label="Verification code"></uui-input>
        <uui-input id="person-name" placeholder="e.g. Jane Doe" label="Person name"></uui-input>
        ${this.providers.find((p) => p.key === this._providerKey)?.supportsComments
          ? html`<uui-input id="comment" placeholder="Comment (optional)" label="Record comment" maxlength="100"></uui-input>`
          : nothing}
        <uui-button look="primary" color="positive" label="Add" ?disabled=${this._busy} @click=${this.#onAdd}>Add</uui-button>
      </div>
    `;
  }

  static override styles = [
    css`
      :host {
        display: block;
      }

      .row {
        display: flex;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }

      uui-input {
        flex: 1;
      }

      .note {
        color: var(--uui-color-text-alt);
      }

      .error {
        color: var(--uui-color-danger);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "crumpled-dns-records": CrumpledDnsRecordsElement;
  }
}
