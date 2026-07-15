#!/bin/bash

rm -rf eos.jira.openapi/JiraApi
MSYS_NO_PATHCONV=1 wsl -e docker run --rm -v "/mnt/${PWD}:/local" openapitools/openapi-generator-cli generate \
    -i https://dac-static.atlassian.com/cloud/jira/platform/swagger-v3.v3.json \
    -g csharp \
    -o /local/eos.jira.openapi/out \
    --additional-properties=apiName=JiraApi,library=httpclient,packageName=JiraApi
#    --openapi-normalizer FILTER="operationId:searchForIssuesUsingJql"
cp -r eos.jira.openapi/out/src/JiraApi eos.jira.openapi/JiraApi
rm -rf eos.jira.openapi/out

