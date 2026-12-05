import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ConfirmDeleteDialog } from '../confirm-delete-dialog';
import { TitleVersionsService } from '../titles/title-versions-service';
import { GameModeDto } from './game-modes-model';
import { GameModesService, maximumGameModes } from './game-modes-service';

@Component({
  selector: 'game-modes',
  imports: [MatButtonModule, MatIconModule, MatProgressSpinnerModule, MatTooltipModule, RouterLink],
  templateUrl: './game-modes.html',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class GameModes implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly gameModesService = inject(GameModesService);
  private readonly versionsService = inject(TitleVersionsService);

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  readonly gameModes = signal<GameModeDto[]>([]);
  readonly searchTerm = signal('');
  readonly filteredGameModes = computed(() => {
    const term = this.searchTerm().trim().toLowerCase();
    return this.gameModes().filter((gameMode) => gameMode.name.toLowerCase().includes(term));
  });
  readonly isLoading = signal(true);
  readonly isDeleting = signal(false);
  readonly isReadOnly = signal(false);
  readonly notFound = signal(false);
  readonly loadFailed = signal(false);
  readonly maximumGameModes = maximumGameModes;

  ngOnInit(): void {
    void this.loadGameModes();
  }

  setSearchTerm(event: Event): void {
    this.searchTerm.set((event.target as HTMLInputElement).value);
  }

  private async loadGameModes(): Promise<void> {
    try {
      const versions = await this.versionsService.loadVersions(this.organizationId(), this.titleId());
      const version = versions.find((item) => item.id === this.versionId());
      if (!version) {
        this.notFound.set(true);
        return;
      }
      this.isReadOnly.set(version.isReadOnly);
      this.gameModes.set(await this.gameModesService.loadGameModes(
        this.organizationId(), this.titleId(), this.versionId(),
      ));
    } catch (error) {
      console.error('Failed to load game modes.', error);
      this.loadFailed.set(true);
    } finally {
      this.isLoading.set(false);
    }
  }

  async deleteGameMode(id: string, name: string): Promise<void> {
    if (this.isDeleting() || this.isReadOnly()) {
      return;
    }
    const confirmed = await firstValueFrom(
      this.dialog.open(ConfirmDeleteDialog, { data: { name } }).afterClosed(),
    );
    if (!confirmed || this.isDeleting() || this.isReadOnly()) {
      return;
    }
    this.isDeleting.set(true);
    try {
      await firstValueFrom(this.http.delete<void>(
        `/organizations/${this.organizationId()}/titles/${this.titleId()}/versions/${this.versionId()}/game-modes/${id}`,
      ));
      const gameModes = this.gameModes().filter((item) => item.id !== id);
      this.gameModes.set(gameModes);
      this.gameModesService.setGameModes(this.titleId(), this.versionId(), gameModes);
    } catch (error) {
      console.error('Failed to delete game mode.', error);
    } finally {
      this.isDeleting.set(false);
    }
  }
}
