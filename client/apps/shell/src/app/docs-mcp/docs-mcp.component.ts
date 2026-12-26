import { ChangeDetectionStrategy, Component, DOCUMENT, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { TranslocoModule } from '@jsverse/transloco';
import { getAppConfigGatewayUrl } from '@yumney/shared/auth';
import { createRestartableTimeout } from '@yumney/shared/models';
import { DiscoveredCapabilitiesService } from './discovered-capabilities.service';
import { DiscoveredCapability } from './discovered-capability';

const CHATGPT_GPT_URL = 'https://chatgpt.com/g/yumney';

@Component({
  selector: 'yn-docs-mcp',
  imports: [TranslocoModule],
  templateUrl: './docs-mcp.component.html',
  styleUrl: './docs-mcp.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DocsMcpComponent {
  // The gateway serves both the app and the MCP server; only in local development they differ.
  protected readonly mcpUrl = `${getAppConfigGatewayUrl() || inject(DOCUMENT).location.origin}/mcp`;
  protected readonly claudeAiAddUrl = `https://claude.ai/settings/connectors/add?url=${encodeURIComponent(this.mcpUrl)}`;
  protected readonly chatGptGptUrl = CHATGPT_GPT_URL;

  protected readonly desktopConfig = JSON.stringify(
    {
      mcpServers: {
        yumney: {
          command: 'npx',
          args: ['-y', 'mcp-remote@latest', this.mcpUrl],
        },
      },
    },
    null,
    2,
  );

  private readonly capabilitiesService = inject(DiscoveredCapabilitiesService);
  private readonly toolsResource = rxResource({ stream: () => this.capabilitiesService.fetchMcpTools() });

  protected readonly tools = computed<DiscoveredCapability[]>(() => (this.toolsResource.hasValue() ? this.toolsResource.value() : []));
  protected readonly toolsLoading = this.toolsResource.isLoading;
  protected readonly copied = signal(false);
  private readonly hideCopied = createRestartableTimeout(2000, () => this.copied.set(false));

  copyDesktopConfig(): void {
    navigator.clipboard
      .writeText(this.desktopConfig)
      .then(() => {
        this.copied.set(true);
        this.hideCopied.start();
      })
      .catch(() => {
        // Clipboard write can fail on insecure contexts or older browsers — the
        // textarea below is selectable as a fallback, so swallow silently.
      });
  }
}
