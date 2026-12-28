// Read identifiers from the Unity inputs when comparing samples from different builds.
import { readFileSync } from 'node:fs';
import { strict as assert } from 'node:assert';

const source=file=>readFileSync(new URL('../../'+file,import.meta.url),'utf8');
const rules=source('Assets/Sim/Canonical/CampaignRun.cs');
const settings=source('ProjectSettings/ProjectSettings.asset');
export const playerVersion=settings.match(/^  bundleVersion: ([0-9.]+)\s*$/m)?.[1];
export const fingerprint=rules.match(/DataHash\s*=\s*"([a-f0-9]{64})"/)?.[1];
export const field=rules.match(/\bFrontierRules\s*=\s*"(field-\d+)-"\s*\+\s*DataHash/)?.[1];
export const archived=rules.match(/\bFirstFieldRules\s*=\s*"(field-\d+)-"\s*\+\s*DataHash/)?.[1];
export const second=rules.match(/\bSecondFieldRules\s*=\s*"(field-\d+)-"\s*\+\s*DataHash/)?.[1];
export const third=rules.match(/\bThirdFieldRules\s*=\s*"(field-\d+)-"\s*\+\s*DataHash/)?.[1];
assert.ok(playerVersion && fingerprint && field && archived && second && third &&
    new Set([field,archived,second,third]).size===4,'Missing or ambiguous project identifiers');
export const fieldId=field+'-'+fingerprint;
export const archivedId=archived+'-'+fingerprint;
export const secondId=second+'-'+fingerprint;
export const thirdId=third+'-'+fingerprint;
