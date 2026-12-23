ARG SAM_ARCH=arm64
FROM public.ecr.aws/sam/build-dotnet10:latest-${SAM_ARCH} AS build
ARG RUNTIME_ID=linux-arm64
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/FellowshipSim.ReportContracts src/FellowshipSim.ReportContracts
COPY src/FellowshipSim.ReportsService src/FellowshipSim.ReportsService
RUN dotnet publish src/FellowshipSim.ReportsService -c Release -r ${RUNTIME_ID} -p:PublishAot=true -o /publish \
    && mkdir /zip \
    && cp /publish/FellowshipSim.ReportsService /zip/bootstrap \
    && chmod 755 /zip/bootstrap \
    && cd /zip \
    && zip -q function.zip bootstrap

FROM scratch
COPY --from=build /zip/function.zip /
