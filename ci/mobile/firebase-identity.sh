#!/usr/bin/env bash
# Run once as the Firebase project administrator after reviewing the identifiers below.
set -euo pipefail
project=firstlight-mobile
repo=PolarBear1017/AnamorphAR
repo_id=1431189598
owner_id=188942802
account=firstlight-distribution
publisher="$account@$project.iam.gserviceaccount.com"
number=$(gcloud projects describe "$project" --format='value(projectNumber)')
test "$number" = 685177015842
pool=firstlight-publish
provider=github-main
workflow="$repo/.github/workflows/mobile.yml@refs/heads/main"
condition="assertion.repository_id == '$repo_id' && assertion.repository_owner_id == '$owner_id'"
condition+=" && assertion.ref == 'refs/heads/main' && assertion.workflow_ref == '$workflow'"
condition+=" && assertion.sub == 'repo:$repo:environment:mobile-firebase'"

gcloud services enable iam.googleapis.com iamcredentials.googleapis.com sts.googleapis.com \
  firebaseappdistribution.googleapis.com --project="$project"
if ! gcloud iam service-accounts describe "$publisher" --project="$project" >/dev/null; then
  gcloud iam service-accounts create "$account" --project="$project" \
    --display-name="First Light App Distribution"
fi
pools=(gcloud iam workload-identity-pools)
scope=(--location=global --project="$project")
if ! "${pools[@]}" describe "$pool" "${scope[@]}" >/dev/null; then
  "${pools[@]}" create "$pool" "${scope[@]}"
fi
provider_scope=("${scope[@]}" --workload-identity-pool="$pool")
if "${pools[@]}" providers describe "$provider" "${provider_scope[@]}" >/dev/null; then
  existing=$("${pools[@]}" providers describe "$provider" "${provider_scope[@]}" --format='value(attributeCondition)')
  [[ "$existing" == "$condition" ]] || { echo 'Existing provider has different restrictions.' >&2; exit 1; }
else
  "${pools[@]}" providers create-oidc "$provider" "${provider_scope[@]}" \
    --issuer-uri=https://token.actions.githubusercontent.com \
    --attribute-mapping='google.subject=assertion.sub,attribute.repository_id=assertion.repository_id' \
    --attribute-condition="$condition"
fi

gcloud projects add-iam-policy-binding "$project" --member="serviceAccount:$publisher" \
  --role=roles/firebaseappdistro.admin --condition=None --quiet >/dev/null
pool_path="projects/$number/locations/global/workloadIdentityPools/$pool"
gcloud iam service-accounts add-iam-policy-binding "$publisher" --project="$project" \
  --role=roles/iam.workloadIdentityUser \
  --member="principalSet://iam.googleapis.com/$pool_path/attribute.repository_id/$repo_id" >/dev/null
echo "FIREBASE_PROVIDER=$pool_path/providers/$provider"
echo "FIREBASE_PUBLISHER=$publisher"
