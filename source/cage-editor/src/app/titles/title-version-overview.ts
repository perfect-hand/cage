import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  OnInit,
  signal,
} from '@angular/core';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { AttributesService } from '../attributes/attributes-service';
import { TagsService } from '../tags/tags-service';
import { CardTypesService } from '../card-types/card-types-service';
import { CardSetsService } from '../card-sets/card-sets-service';
import { GameModesService } from '../game-modes/game-modes-service';
import { GameLevelsService } from '../game-levels/game-levels-service';
import { DeckListsService } from '../deck-lists/deck-lists-service';
import { TriggerDto } from '../triggers/trigger-model';
import { TitleVersionDto } from './title-versions-model';
import { TitleVersionsService } from './title-versions-service';
import { firstValueFrom } from 'rxjs';

@Component({
  selector: 'title-version-overview',
  imports: [DatePipe, MatProgressSpinnerModule, RouterLink],
  templateUrl: './title-version-overview.html',
  styleUrl: './title-version-overview.scss',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class TitleVersionOverview implements OnInit {
  private readonly versionsService = inject(TitleVersionsService);
  private readonly http = inject(HttpClient);
  private readonly attributesService = inject(AttributesService);
  private readonly tagsService = inject(TagsService);
  private readonly cardTypesService = inject(CardTypesService);
  private readonly cardSetsService = inject(CardSetsService);
  private readonly gameModesService = inject(GameModesService);
  private readonly gameLevelsService = inject(GameLevelsService);
  private readonly deckListsService = inject(DeckListsService);

  readonly organizationId = input.required<string>();
  readonly titleId = input.required<string>();
  readonly versionId = input.required<string>();
  private readonly versions = signal<TitleVersionDto[]>([]);

  readonly version = signal<TitleVersionDto | undefined>(undefined);
  readonly parentVersionName = computed(() => {
    const parentVersionId = this.version()?.parentVersionId;
    return parentVersionId
      ? this.versions().find((version) => version.id === parentVersionId)?.name
      : undefined;
  });
  readonly attributeCount = signal(0);
  readonly tagCount = signal(0);
  readonly cardTypeCount = signal(0);
  readonly cardSetCount = signal(0);
  readonly cardCount = signal(0);
  readonly gameModeCount = signal(0);
  readonly triggerCount = signal(0);
  readonly gameLevelCount = signal(0);
  readonly deckListCount = signal(0);
  readonly isLoading = signal(true);
  readonly notFound = signal(false);

  ngOnInit(): void {
    void this.loadOverview();
  }

  private async loadOverview(): Promise<void> {
    try {
      const versions = await this.versionsService.loadVersions(
        this.organizationId(),
        this.titleId(),
      );
      this.versions.set(versions);

      const version = versions.find((item) => item.id === this.versionId());
      if (!version) {
        this.notFound.set(true);
        return;
      }
      this.version.set(version);

      const [attributes, tags, cardSets, cardTypes, gameModes, gameLevels, deckLists] =
        await Promise.all([
          this.attributesService.loadAttributes(this.organizationId(), this.titleId(), version.id),
          this.tagsService.loadTags(this.organizationId(), this.titleId(), version.id),
          this.cardSetsService.loadCardSets(this.organizationId(), this.titleId(), version.id),
          this.cardTypesService.loadCardTypes(this.organizationId(), this.titleId(), version.id),
          this.gameModesService.loadGameModes(this.organizationId(), this.titleId(), version.id),
          this.gameLevelsService.loadGameLevels(this.organizationId(), this.titleId(), version.id),
          this.deckListsService.loadDeckLists(this.organizationId(), this.titleId(), version.id),
        ]);
      this.attributeCount.set(attributes.length);
      this.tagCount.set(tags.length);
      this.cardSetCount.set(cardSets.length);
      this.cardTypeCount.set(cardTypes.length);
      this.gameModeCount.set(gameModes.length);
      const triggerCollections = await Promise.all(gameModes.map((gameMode) =>
        firstValueFrom(this.http.get<TriggerDto[]>(
          `/organizations/${this.organizationId()}/titles/${this.titleId()}/versions/${version.id}/game-modes/${gameMode.id}/triggers`,
        )),
      ));
      this.triggerCount.set(triggerCollections.reduce((count, triggers) => count + triggers.length, 0));
      this.gameLevelCount.set(gameLevels.length);
      this.deckListCount.set(deckLists.length);
      this.cardCount.set(cardSets.reduce((count, cardSet) => count + cardSet.cardCount, 0));
    } catch (error) {
      console.error('Failed to load title version overview.', error);
    } finally {
      this.isLoading.set(false);
    }
  }
}
